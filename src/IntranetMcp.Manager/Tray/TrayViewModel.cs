using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Autostart;
using IntranetMcp.Manager.Approvals;
using IntranetMcp.Manager.Hosting;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Tray;

/// <summary>Tray icon and menu (tray spec).</summary>
internal sealed partial class TrayViewModel : ObservableObject
{
    private readonly AccessController _access;
    private readonly AutostartManager _autostart;
    private readonly ManagerEnvironment _environment;
    private readonly IWindowService _windows;
    private readonly ApprovalPresenter _approvals;
    private readonly SignInFlow _signIn;
    private readonly AppShutdown _shutdown;

    public TrayViewModel(StatusService status, AccessController access, AutostartManager autostart, ManagerEnvironment environment,
        IWindowService windows, ApprovalPresenter approvals, SignInFlow signIn, AppShutdown shutdown)
    {
        Status = status;
        _access = access;
        _autostart = autostart;
        _environment = environment;
        _windows = windows;
        _approvals = approvals;
        _signIn = signIn;
        _shutdown = shutdown;
        status.PropertyChanged += OnStatusChanged;
    }

    public StatusService Status { get; }

    public string PauseText => _access.Paused ? "Resume access" : "Pause access";

    public bool IsAutostartEnabled => _autostart.GetState(_environment.ExecutablePath) == AutostartState.On;

    [RelayCommand]
    private void OpenManager() => _windows.Show(PageKey.Overview);

    [RelayCommand]
    private void ShowApprovals() => _approvals.ShowAll();

    [RelayCommand]
    private Task SignInAsync() => _signIn.StartAsync();

    [RelayCommand]
    private void TogglePause()
    {
        if (_access.Paused)
        {
            _access.Resume();
        }
        else
        {
            _access.Pause();
        }
    }

    [RelayCommand]
    private void ToggleAutostart()
    {
        if (IsAutostartEnabled)
        {
            _autostart.Disable();
        }
        else
        {
            _autostart.Enable(_environment.ExecutablePath);
        }

        OnPropertyChanged(nameof(IsAutostartEnabled));
    }

    [RelayCommand]
    private void Quit() => _shutdown.Request();

    private void OnStatusChanged(object? sender, PropertyChangedEventArgs e)
    {
        OnPropertyChanged(nameof(PauseText));
        OnPropertyChanged(nameof(IsAutostartEnabled));
    }
}
