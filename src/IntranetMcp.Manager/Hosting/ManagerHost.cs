using System.IO;
using IntranetMcp.Browser;
using IntranetMcp.Core;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Audit;
using IntranetMcp.Core.Autostart;
using IntranetMcp.Core.Clients;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Sites;
using IntranetMcp.Core.Tools;
using IntranetMcp.Manager.Platform;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;

namespace IntranetMcp.Manager.Hosting;

/// <summary>Composition root of the manager: stores, access control, browser, tools, MCP over the pipe.</summary>
internal static class ManagerHost
{
    public static IHost Build(string userSid, string? instance, AppPaths paths, Action<IServiceCollection>? addUi = null, TimeProvider? clock = null)
    {
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            DisableDefaults = true,
            ContentRootPath = AppContext.BaseDirectory,
        });
        builder.Services.AddSerilog(Log.Logger);

        var time = clock ?? TimeProvider.System;
        var firstStart = !File.Exists(paths.SettingsFile);
        var environment = new ManagerEnvironment(Environment.ProcessPath ?? throw new InvalidOperationException("Process path unknown."), firstStart);
        builder.Services.AddSingleton(environment);
        builder.Services.AddSingleton(paths);
        builder.Services.AddSingleton(time);
        builder.Services.AddSingleton(EdgeInstallation.Detect());

        var settings = new SettingsStore(paths.SettingsFile, time);
        settings.Load();
        var rules = new SiteRuleStore(paths.SitesFile, time);
        rules.Load();
        var session = new SessionAllowances();
        var broker = new ApprovalBroker(time, () => settings.Current.ApprovalTimeout, (p, m) => rules.SetMode(p, m, RuleSource.Dialog), session);
        var access = new AccessController(() => rules.Current, () => settings.Current.ToolPermissions, broker, session);
        var browser = new PlaywrightBrowser(new PlaywrightBrowserOptions(paths.BrowserProfileDirectory, () => settings.Current.Browser));
        var audit = new SqliteAuditLog(paths.AuditDatabase);
        var tools = new ToolEnvironment(browser, access, () => settings.Current, [new DocumentTextExtractor()], time);
        builder.Services.AddSingleton(settings);
        builder.Services.AddSingleton(rules);
        builder.Services.AddSingleton(session);
        builder.Services.AddSingleton(broker);
        builder.Services.AddSingleton(access);
        builder.Services.AddSingleton(browser);
        builder.Services.AddSingleton(audit);
        builder.Services.AddSingleton<IAuditLog>(audit);
        builder.Services.AddSingleton(tools);
        builder.Services.AddSingleton(sp => new ToolGate(tools, audit, sp.GetRequiredService<ILoggerFactory>().CreateLogger<ToolGate>()));
        builder.Services.AddSingleton<ToolRegistry>();
        builder.Services.AddSingleton(sp => new McpSession(sp.GetRequiredService<ToolRegistry>(), sp.GetRequiredService<ILoggerFactory>(), sp));
        builder.Services.AddHostedService<ToolPublisher>();
        builder.Services.AddHostedService<Maintenance>();
        builder.Services.AddSingleton(_ => UpdateService.Create(environment, browser));
        builder.Services.AddHostedService<UpdateCheck>();
        builder.Services.AddSingleton(new PipeServerSettings(UserScope.PipeName(userSid, instance), userSid));
        builder.Services.AddSingleton<PipeServer>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<PipeServer>());

        builder.Services.AddSingleton<IAutostartStore>(new RegistryAutostartStore());
        builder.Services.AddSingleton(sp => new AutostartManager(sp.GetRequiredService<IAutostartStore>()));
        builder.Services.AddSingleton(new ClientSetupService(new ClientEnvironment(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            environment.BridgeExePath,
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData))));

        addUi?.Invoke(builder.Services);
        return builder.Build();
    }
}

/// <summary>The installed Microsoft Edge as the Browser page shows it, for example "Microsoft Edge 140.0.3485.54".</summary>
internal sealed record EdgeInstallation(string Description)
{
    public static EdgeInstallation Detect()
    {
        var x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var x64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var exe = new[] { x86, x64 }.Select(p => Path.Combine(p, "Microsoft", "Edge", "Application", "msedge.exe")).FirstOrDefault(File.Exists);
        return new(exe is null ? EdgeBrowser.NotFound : $"Microsoft Edge {System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).ProductVersion}");
    }
}

/// <summary>Facts about the running manager.</summary>
/// <param name="ExecutablePath">Actual path of IntranetMcpManager.exe; autostart and client entries point next to it.</param>
/// <param name="FirstStart">No settings file existed before this start.</param>
internal sealed record ManagerEnvironment(string ExecutablePath, bool FirstStart = false)
{
    public string Directory => Path.GetDirectoryName(ExecutablePath) ?? AppContext.BaseDirectory;

    /// <summary>IntranetMcp.exe next to the manager; MCP clients start this one with --stdio.</summary>
    public string BridgeExePath => Path.Combine(Directory, ProductInfo.BridgeExeName);

    /// <summary>Velopack layout: %LOCALAPPDATA%\IntranetMcp\current\; else the portable zip.</summary>
    public bool IsInstalled =>
        string.Equals(Path.GetFileName(Directory), "current", StringComparison.OrdinalIgnoreCase)
        && string.Equals(Path.GetFileName(Path.GetDirectoryName(Directory)), ProductInfo.InstallFolderName, StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Keeps the tool list of every session in line with the tool permissions (blocked tools are not listed) and
/// remembers the last site that needed sign-in as start page of the sign-in window.
/// </summary>
internal sealed class ToolPublisher(ToolGate gate, ToolRegistry registry, SettingsStore settings, ToolEnvironment tools, PlaywrightBrowser browser) : IHostedService
{
    private IReadOnlyList<ModelContextProtocol.Server.McpServerTool> _all = [];

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _all = ToolCatalog.Create(gate);
        Publish();
        settings.Changed += OnSettingsChanged;
        tools.SignInNeeded += OnSignInNeeded;
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        settings.Changed -= OnSettingsChanged;
        tools.SignInNeeded -= OnSignInNeeded;
        await browser.DisposeAsync().ConfigureAwait(false);
    }

    private void OnSettingsChanged(object? sender, EventArgs e) => Publish();

    private void OnSignInNeeded(object? sender, Uri url) =>
        settings.Update(s => s.Browser.LastSignInUrl = url.GetLeftPart(UriPartial.Path));

    private void Publish() => ToolCatalog.Publish(registry, _all, settings.Current.ToolPermissions);
}
