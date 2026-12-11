using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using IntranetMcp.Core.Access;
using IntranetMcp.Manager;
using IntranetMcp.Manager.Approvals;
using IntranetMcp.Manager.Pages;
using IntranetMcp.Manager.Shell;
using IntranetMcp.Manager.Tray;
using Microsoft.Extensions.DependencyInjection;

namespace IntranetMcp.Screenshots;

/// <summary>
/// Renders the real Manager views with placeholder data (see <see cref="Fixture"/>) to docs/manual/images/*.png.
/// Usage: IntranetMcp.Screenshots.exe [repository root]. Exit code 1 when a view fails to render.
/// </summary>
internal static partial class Program
{
    /// <summary>Pixels per DIP: 2 gives sharp images; the manual shows them at half size.</summary>
    private const double Scale = 2.0;

    [STAThread]
    public static int Main(string[] args)
    {
        var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        if (!Directory.Exists(Path.Combine(root, "docs", "manual")))
        {
            Console.Error.WriteLine($"docs/manual not found below {root}.");
            return 2;
        }

        var images = Path.Combine(root, "docs", "manual", "images");
        Directory.CreateDirectory(images);
        // A test instance never touches a running Manager (pipe, mutex).
        Environment.SetEnvironmentVariable(Core.InstanceName.EnvironmentVariable, "screenshots");

        // Dates and numbers as in the manual, whatever the runner's region is.
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

        var app = new App();
        app.InitializeComponent();
        app.ThemeMode = ThemeMode.Light;
        var exit = 0;
        app.Startup += async (_, _) =>
        {
            try
            {
                await RunAsync(app, images);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                exit = 1;
            }
            finally
            {
                app.Shutdown(exit);
            }
        };
        app.Run();
        return exit;
    }

    private static async Task RunAsync(App app, string images)
    {
        await using var fx = await Fixture.CreateAsync(app);
        var services = fx.Services;
        var main = services.GetRequiredService<MainViewModel>();
        var window = new MainWindow { DataContext = main };
        foreach (var (key, file) in new[]
        {
            (PageKey.Overview, "page-overview.png"),
            (PageKey.Sites, "page-sites.png"),
            (PageKey.Log, "page-log.png"),
            (PageKey.Browser, "page-browser.png"),
            (PageKey.Tools, "page-tools.png"),
            (PageKey.Clients, "page-clients.png"),
            (PageKey.Settings, "page-settings.png"),
        })
        {
            main.Navigate(key);
            switch (main.Page)
            {
                case LogViewModel log:
                    await WaitAsync(() => log.Rows.Count > 0, "log rows");
                    log.Selected = log.Rows.FirstOrDefault(r => r.Record.Result == CallResult.Denied) ?? log.Rows[0];
                    break;
                case SitesViewModel sites:
                    await WaitAsync(() => sites.Rules.Count > 0, "rules");
                    sites.TestUrl = "https://wiki.example.local/display/HR/Salaries";
                    sites.TestCommand.Execute(null);
                    break;
                case OverviewViewModel overview:
                    await WaitAsync(() => overview.Recent.Count > 0, "recent activity");
                    break;
            }

            await SettleAsync();
            await RenderDetachedAsync(window, key == PageKey.Log ? 1400 : 1180, 780, Path.Combine(images, file), fx.Root);
        }

        window.AllowClose = true;
        window.Close();

        var prompt = await fx.WaitingApprovalAsync();
        var dialog = new ApprovalWindow(new ApprovalViewModel(prompt, services.GetRequiredService<ApprovalBroker>(), Fixture.Clock));
        await SettleAsync();
        await RenderDetachedAsync(dialog, 560, null, Path.Combine(images, "approval.png"), fx.Root);
        dialog.CloseSettled();

        var menu = new TrayMenuWindow { DataContext = services.GetRequiredService<TrayViewModel>() };
        services.GetRequiredService<StatusService>().Refresh();
        await SettleAsync();
        await RenderDetachedAsync(menu, 340, null, Path.Combine(images, "tray.png"), fx.Root);
        menu.Close();
    }

    private static async Task WaitAsync(Func<bool> condition, string what)
    {
        for (var i = 0; i < 100; i++)
        {
            if (condition())
            {
                return;
            }

            await Task.Delay(50);
        }

        throw new TimeoutException($"Waiting for {what} timed out.");
    }

    /// <summary>
    /// Moves the window's content into a borderless host of a fixed size outside the screen: the runner's screen is
    /// small and Windows shrinks a normal window to it.
    /// </summary>
    private static async Task RenderDetachedAsync(Window window, double width, double? height, string path, string tempRoot)
    {
        var content = (FrameworkElement)window.Content;
        window.Content = null;
        var host = new Border
        {
            Child = content,
            Width = width,
            Height = height ?? double.NaN,
            DataContext = window.DataContext,
            Background = window.Background,
            UseLayoutRounding = true,
        };
        TextElement.SetFontFamily(host, window.FontFamily);
        TextElement.SetForeground(host, window.Foreground);
        foreach (var key in window.Resources.Keys)
        {
            host.Resources[key] = window.Resources[key];
        }

        using var source = new HwndSource(new HwndSourceParameters("IntranetMcp screenshots", (int)width, (int)(height ?? 400))
        {
            PositionX = -20000,
            PositionY = -20000,
            WindowStyle = unchecked((int)0x90000000), // WS_POPUP | WS_VISIBLE
            // WS_EX_TOOLWINDOW: not in the taskbar; WS_EX_NOACTIVATE: never active, so no control gets keyboard focus.
            ExtendedWindowStyle = 0x00000080 | 0x08000000,
        })
        {
            RootVisual = host,
            SizeToContent = height is null ? SizeToContent.Height : SizeToContent.Manual,
        };
        await SettleAsync();
        await GrowToContentAsync(source, host, height);
        ReplacePaths(host, tempRoot);
        // A focused text box shows a blinking caret: the image would depend on the moment it is taken.
        Keyboard.ClearFocus();
        await SettleAsync();
        Save(Render(host), path);
        source.RootVisual = null;
        host.Child = null;
        window.Content = content;
    }

    /// <summary>
    /// Grows a host of fixed height until no page scrolls any more: the manual shows the whole page, not the part
    /// that fits the window. The log keeps its height; its list scrolls by design and the fixture fills it.
    /// </summary>
    private static async Task GrowToContentAsync(HwndSource source, Border host, double? height)
    {
        if (height is null)
        {
            return;
        }

        for (var i = 0; i < 5; i++)
        {
            var hidden = Descendants(host).OfType<ScrollViewer>()
                .Where(v => v.VerticalScrollBarVisibility == ScrollBarVisibility.Auto && v.ScrollableHeight > 0.5)
                .Select(v => v.ScrollableHeight)
                .DefaultIfEmpty(0)
                .Max();
            if (hidden <= 0.5)
            {
                return;
            }

            // The popup clips its content to its own size: let it follow the host's new fixed height.
            host.Height = Math.Ceiling(host.ActualHeight + hidden);
            source.SizeToContent = SizeToContent.Height;
            await SettleAsync();
        }
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            yield return node;
            var count = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;
            for (var i = 0; i < count; i++)
            {
                stack.Push(VisualTreeHelper.GetChild(node, i));
            }
        }
    }

    /// <summary>Shows placeholder paths instead of the temporary folder of this run (texts only).</summary>
    private static void ReplacePaths(DependencyObject root, string tempRoot)
    {
        string Swap(string text) => text
            .Replace(Path.Combine(tempRoot, "data"), @"C:\Users\max.muster\AppData\Local\IntranetMcpData", StringComparison.OrdinalIgnoreCase)
            .Replace(Path.Combine(tempRoot, "profile"), @"C:\Users\max.muster", StringComparison.OrdinalIgnoreCase);

        var stack = new Stack<DependencyObject>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var node = stack.Pop();
            switch (node)
            {
                case TextBlock { Text: { Length: > 0 } text } block when Swap(text) is var swapped && swapped != text:
                    block.Text = swapped;
                    break;
                case TextBox { Text: { Length: > 0 } text } box when Swap(text) is var swapped && swapped != text:
                    box.Text = swapped;
                    break;
            }

            var count = node is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetChildrenCount(node) : 0;
            for (var i = 0; i < count; i++)
            {
                stack.Push(VisualTreeHelper.GetChild(node, i));
            }
        }
    }

    private static async Task SettleAsync()
    {
        for (var i = 0; i < 5; i++)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(100);
        }
    }

    private static RenderTargetBitmap Render(FrameworkElement element)
    {
        element.UpdateLayout();
        var width = Math.Ceiling(element.ActualWidth);
        var height = Math.Ceiling(element.ActualHeight);
        if (width < 1 || height < 1)
        {
            throw new InvalidOperationException($"{element.GetType().Name} has no size.");
        }

        var bitmap = new RenderTargetBitmap((int)(width * Scale), (int)(height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        var background = new DrawingVisual();
        using (var dc = background.RenderOpen())
        {
            var brush = (element as Control)?.Background ?? (element as Border)?.Background ?? Brushes.White;
            dc.DrawRectangle(brush, null, new Rect(0, 0, width, height));
        }

        bitmap.Render(background);
        bitmap.Render(element);
        bitmap.Freeze();
        return bitmap;
    }

    private static void Save(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
        Console.WriteLine($"Wrote {path} ({bitmap.PixelWidth}×{bitmap.PixelHeight})");
    }
}
