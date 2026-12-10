using System.Windows;
using IntranetMcp.Browser;
using IntranetMcp.Core;
using Velopack;

namespace IntranetMcp.Manager;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack must run first: during install, update and uninstall it starts the exe with its own arguments,
        // runs the hook and exits before anything else happens (same as the other MCP servers).
        VelopackApp.Build().SetArgs(args).Run();

        var app = new App();
        app.InitializeComponent();
        var paths = AppPaths.ForCurrentUser();
        var window = new Window
        {
            Title = ProductInfo.DisplayName,
            Width = 560,
            Height = 220,
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Content = new System.Windows.Controls.TextBlock
            {
                Margin = new Thickness(24),
                TextWrapping = TextWrapping.Wrap,
                Text = $"Foundation build of {ProductInfo.DisplayName}.\n\n" +
                       $"Data folder: {paths.DataDirectory}\nBrowser: Microsoft Edge (channel {EdgeBrowser.Channel})\n\n" +
                       "Tray, site rules, approvals and tools arrive with milestones M2–M4.",
            },
        };
        return app.Run(window);
    }
}
