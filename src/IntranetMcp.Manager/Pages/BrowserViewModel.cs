using System.Diagnostics;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Browser;
using IntranetMcp.Core;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Pages;

/// <summary>Browser page (manager-ui and browser-session specs).</summary>
internal sealed partial class BrowserViewModel : ObservableObject, IPage
{
    private readonly PlaywrightBrowser _browser;
    private readonly SettingsStore _settings;
    private readonly SignInFlow _signIn;
    private readonly AppPaths _paths;

    public BrowserViewModel(StatusService status, PlaywrightBrowser browser, SettingsStore settings, SignInFlow signIn, AppPaths paths)
    {
        Status = status;
        _browser = browser;
        _settings = settings;
        _signIn = signIn;
        _paths = paths;
        status.PropertyChanged += (_, _) => OnPropertyChanged(nameof(SignInState));
        Load();
    }

    public StatusService Status { get; }

    public string EdgeVersion { get; } = FindEdgeVersion();

    public string ProfileFolder => _paths.BrowserProfileDirectory;

    public string SignInState => Status.SignInNeeded ? "Sign-in needed"
        : !Directory.Exists(_paths.BrowserProfileDirectory) ? "Not signed in"
        : "Sign-ins and cookies are kept in the profile";

    [ObservableProperty]
    public partial string StartUrl { get; set; } = string.Empty;

    [ObservableProperty]
    public partial bool ShowBrowser { get; set; }

    [ObservableProperty]
    public partial string WindowsSignInFor { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SignInHosts { get; set; } = string.Empty;

    [ObservableProperty]
    public partial int PageTimeoutSeconds { get; set; }

    [ObservableProperty]
    public partial int MaxTabs { get; set; }

    [ObservableProperty]
    public partial int IdleCloseMinutes { get; set; }

    [ObservableProperty]
    public partial string Message { get; set; } = string.Empty;

    public void OnShown()
    {
        Load();
        OnPropertyChanged(nameof(SignInState));
    }

    [RelayCommand]
    private Task SignInAsync() =>
        _signIn.StartAsync(Uri.TryCreate(StartUrl.Trim(), UriKind.Absolute, out var url) ? url : null);

    [RelayCommand]
    private void Save()
    {
        _settings.Update(s =>
        {
            s.Browser.ShowBrowser = ShowBrowser;
            s.Browser.WindowsSignInFor = Lines(WindowsSignInFor);
            s.SignInHosts = Lines(SignInHosts);
            s.Browser.PageTimeoutSeconds = PageTimeoutSeconds;
            s.Browser.MaxTabs = MaxTabs;
            s.Browser.IdleCloseMinutes = IdleCloseMinutes;
        });
        Load();
        Message = "Saved. Windows sign-in hosts and visibility apply when the browser starts next.";
    }

    [RelayCommand]
    private async Task RestartBrowserAsync()
    {
        await _browser.CloseAsync().ConfigureAwait(true);
        Message = "Closed. The browser starts with the next call.";
    }

    [RelayCommand]
    private async Task ClearAsync()
    {
        if (!PageSupport.Confirm("Delete all sign-ins and cookies of the Intranet MCP browser profile? You will have to sign in again."))
        {
            return;
        }

        try
        {
            await _browser.ClearProfileAsync(CancellationToken.None).ConfigureAwait(true);
            Message = "Sign-ins and cookies deleted.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Message = $"Could not delete the profile: {ex.Message}";
        }

        OnPropertyChanged(nameof(SignInState));
    }

    private void Load()
    {
        var s = _settings.Current;
        ShowBrowser = s.Browser.ShowBrowser;
        WindowsSignInFor = string.Join(Environment.NewLine, s.Browser.WindowsSignInFor);
        SignInHosts = string.Join(Environment.NewLine, s.SignInHosts);
        PageTimeoutSeconds = s.Browser.PageTimeoutSeconds;
        MaxTabs = s.Browser.MaxTabs;
        IdleCloseMinutes = s.Browser.IdleCloseMinutes;
        StartUrl = s.Browser.LastSignInUrl ?? string.Empty;
    }

    private static List<string> Lines(string text) =>
        [.. text.Split(['\r', '\n', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];

    private static string FindEdgeVersion()
    {
        var x86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        var x64 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var exe = new[] { x86, x64 }.Select(p => Path.Combine(p, "Microsoft", "Edge", "Application", "msedge.exe")).FirstOrDefault(File.Exists);
        return exe is null ? EdgeBrowser.NotFound : $"Microsoft Edge {FileVersionInfo.GetVersionInfo(exe).ProductVersion}";
    }
}
