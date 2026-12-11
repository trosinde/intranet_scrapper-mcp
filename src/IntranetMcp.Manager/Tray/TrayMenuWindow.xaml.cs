using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace IntranetMcp.Manager.Tray;

/// <summary>
/// The tray menu as a small borderless window (like the SonarQube MCP Manager), so states can carry colours.
/// Opens at the cursor, closes on Escape, on losing focus and after every choice.
/// </summary>
internal sealed partial class TrayMenuWindow : Window
{
    public TrayMenuWindow()
    {
        InitializeComponent();
    }

    /// <summary>Shows the menu with its bottom-right corner near the cursor, inside the work area.</summary>
    public void ShowAtCursor()
    {
        Show();
        UpdateLayout();
        var dpi = VisualTreeHelper.GetDpi(this);
        var (x, y) = NativeMethods.GetCursorPos(out var point) ? (point.X / dpi.DpiScaleX, point.Y / dpi.DpiScaleY) : (0.0, 0.0);
        var area = SystemParameters.WorkArea;
        Left = Math.Max(area.Left, Math.Min(x - ActualWidth + 10, area.Right - ActualWidth));
        Top = Math.Max(area.Top, Math.Min(y - ActualHeight + 10, area.Bottom - ActualHeight));
        Activate();
    }

    /// <summary>Every entry closes the menu first; its command then runs.</summary>
    private void OnItem(object sender, RoutedEventArgs e) => Hide();

    private void OnDeactivated(object? sender, EventArgs e) => Hide();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
        }
    }

    private static class NativeMethods
    {
        [StructLayout(LayoutKind.Sequential)]
        public record struct Point(int X, int Y);

        [DllImport("user32.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool GetCursorPos(out Point point);
    }
}
