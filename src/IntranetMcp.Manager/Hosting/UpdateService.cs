using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Core.Updates;
using Microsoft.Extensions.Hosting;
using Velopack;
using Velopack.Sources;

namespace IntranetMcp.Manager.Hosting;

internal enum UpdateState
{
    Portable,
    Checking,
    UpToDate,
    Available,
    Applying,
    Failed,
}

/// <summary>
/// Updates from the GitHub releases of this repository (family update standard, change align-updates): silent check at
/// start and every six hours, offer in the footer, yes/no question, Edge closed and servers stopped before the swap,
/// restart in the tray. Only the installed copy updates itself; the portable zip and development builds never check.
/// </summary>
internal sealed partial class UpdateService : ObservableObject
{
    public const string Repository = "https://github.com/trosinde/intranet_scrapper-mcp";

    private readonly UpdateManager? _manager;
    private readonly IAsyncDisposable? _browser;
    private UpdateInfo? _pending;

    private UpdateService(UpdateManager? manager, IAsyncDisposable? browser)
    {
        _manager = manager;
        _browser = browser;
        State = manager is null ? UpdateState.Portable : UpdateState.UpToDate;
    }

    public static string InstalledVersion => McpSession.ServerVersion.Split('+')[0];

    public static UpdateService Create(ManagerEnvironment environment, object browser)
    {
        ArgumentNullException.ThrowIfNull(environment);
        if (!environment.IsInstalled)
        {
            return new UpdateService(null, null);
        }

        try
        {
            var manager = new UpdateManager(new GithubSource(Repository, null, UpdatePolicy.IncludePrereleases(InstalledVersion)));
            return new UpdateService(manager.IsInstalled && !manager.IsPortable ? manager : null, browser as IAsyncDisposable);
        }
        catch (Exception ex) when (ex is InvalidOperationException or NotSupportedException or IOException or UnauthorizedAccessException)
        {
            // Dev build or broken install: run without updates rather than not at all.
            return new UpdateService(null, null);
        }
    }

    public bool IsInstalled => _manager is not null;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText), nameof(CanApply))]
    public partial UpdateState State { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string? AvailableVersion { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    public partial string? Error { get; private set; }

    public bool CanApply => State == UpdateState.Available;

    public string StatusText => State switch
    {
        UpdateState.Portable => "Updates: portable version",
        UpdateState.Checking => "Updates: checking …",
        UpdateState.UpToDate => "Updates: up to date",
        UpdateState.Available => $"Update available ({AvailableVersion})",
        UpdateState.Applying => "Installing update …",
        _ => $"Updates: error ({Error})",
    };

    public async Task CheckAsync(CancellationToken ct = default)
    {
        if (_manager is null || State is UpdateState.Applying or UpdateState.Checking)
        {
            return;
        }

        State = UpdateState.Checking;
        try
        {
            _pending = await _manager.CheckForUpdatesAsync().ConfigureAwait(true);
            AvailableVersion = _pending?.TargetFullRelease.Version.ToString();
            Error = null;
            State = _pending is null ? UpdateState.UpToDate : UpdateState.Available;
        }
#pragma warning disable CA1031 // Network, GitHub or Velopack: any failure only shows "Updates: error" in the footer.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            Error = ex.Message;
            State = UpdateState.Failed;
        }
    }

    /// <summary>Footer "Install update": asks first; nothing is downloaded when the user says no.</summary>
    public async Task ConfirmAndApplyAsync(CancellationToken ct = default)
    {
        if (!CanApply)
        {
            return;
        }

        var answer = MessageBox.Show(
            $"Intranet MCP {AvailableVersion} is available (installed: {InstalledVersion}).\n\n" +
            "Update now? Edge and running server instances are closed and the Manager restarts in the tray. " +
            "Your AI clients start the server again on their next call.",
            "Update available", MessageBoxButton.YesNo, MessageBoxImage.Question);
        if (answer == MessageBoxResult.Yes)
        {
            await ApplyAsync(ct).ConfigureAwait(true);
        }
    }

    private async Task ApplyAsync(CancellationToken ct)
    {
        if (_manager is null || _pending is null || State != UpdateState.Available)
        {
            return;
        }

        State = UpdateState.Applying;
        try
        {
            await _manager.DownloadUpdatesAsync(_pending, null, ct).ConfigureAwait(true);

            // Edge is not in the install folder, so Velopack would not stop it: close it here. Velopack stops the
            // bridges (IntranetMcp.exe) running from the install folder before it swaps the files.
            if (_browser is not null)
            {
                await _browser.DisposeAsync().ConfigureAwait(true);
            }

            _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease, [Core.ProductInfo.AutostartSwitch]);
        }
#pragma warning disable CA1031 // Any failure is shown; the running version stays.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            Error = ex.Message;
            State = UpdateState.Failed;
        }
    }
}

/// <summary>Silent check at start and every six hours while the Manager runs.</summary>
internal sealed class UpdateCheck(UpdateService updates, TimeProvider time) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!updates.IsInstalled)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            _ = Application.Current?.Dispatcher.InvokeAsync(() => updates.CheckAsync(stoppingToken));
            try
            {
                await Task.Delay(UpdatePolicy.CheckInterval, time, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
