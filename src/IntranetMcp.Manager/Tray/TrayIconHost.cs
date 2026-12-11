using System.Runtime.InteropServices;
using H.NotifyIcon;
using Microsoft.Extensions.Logging;

namespace IntranetMcp.Manager.Tray;

/// <summary>Creates the tray icon from <c>TrayResources.xaml</c> and binds it to <see cref="TrayViewModel"/>.</summary>
internal sealed partial class TrayIconHost(App app, TrayViewModel viewModel, ILogger<TrayIconHost> logger) : IDisposable
{
    private TaskbarIcon? _icon;
    private TrayMenuWindow? _menu;

    /// <summary>
    /// Shows the icon. Without a taskbar (no shell, Explorer restarting, CI) the server keeps running;
    /// MCP clients must not lose the server because of the icon.
    /// </summary>
    public void Show()
    {
        try
        {
            _icon = (TaskbarIcon)app.FindResource("TrayIcon");
            _icon.DataContext = viewModel;
            _menu = new TrayMenuWindow { DataContext = viewModel };
            // Left or right click opens the menu at the cursor.
            _icon.TrayLeftMouseUp += (_, _) => _menu.ShowAtCursor();
            _icon.TrayRightMouseUp += (_, _) => _menu.ShowAtCursor();
            // Double-click opens the window on Overview.
            _icon.TrayMouseDoubleClick += (_, _) =>
            {
                _menu.Hide();
                viewModel.OpenManagerCommand.Execute(null);
            };
            // No efficiency mode: Windows would throttle the process and slow down MCP answers.
            _icon.ForceCreate(enablesEfficiencyMode: false);
        }
        catch (Exception ex) when (ex is InvalidOperationException or COMException or ExternalException)
        {
            LogTrayFailed(logger, ex);
        }
    }

    public void Dispose()
    {
        _menu?.Close();
        _icon?.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Tray icon could not be created; the server keeps running")]
    private static partial void LogTrayFailed(ILogger logger, Exception exception);
}
