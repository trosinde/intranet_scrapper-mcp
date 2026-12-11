namespace IntranetMcp.Manager.Shell;

/// <summary>Opens the main window on a page; used by the tray, toasts and pages that link to other pages.</summary>
internal interface IWindowService
{
    /// <summary>Shows the window on <paramref name="page"/>. Any thread.</summary>
    void Show(PageKey page);

    /// <summary>True when the main window is the active window (approval-flow spec: toast only otherwise).</summary>
    bool IsActive { get; }
}

/// <summary>Creates the window on first use and keeps it; closing only hides it.</summary>
internal sealed class WindowService(MainViewModel main, Platform.UiDispatcher ui) : IWindowService
{
    private MainWindow? _window;

    /// <summary>The window, once it was shown (screenshot tool).</summary>
    public MainWindow? Window => _window;

    public bool IsActive => _window is { IsVisible: true, IsActive: true };

    public void Show(PageKey page) => ui.Post(() =>
    {
        main.Navigate(page);
        _window ??= new MainWindow { DataContext = main };
        _window.ShowAndActivate();
    });

    /// <summary>Quit: the window may close for real.</summary>
    public void Close()
    {
        if (_window is not null)
        {
            _window.AllowClose = true;
            _window.Close();
        }
    }
}
