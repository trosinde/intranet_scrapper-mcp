using IntranetMcp.Manager.Approvals;
using IntranetMcp.Manager.Pages;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Tray;
using Microsoft.Extensions.DependencyInjection;

namespace IntranetMcp.Manager.Shell;

/// <summary>Registers and starts the WPF part: window, pages, tray, approvals.</summary>
internal static class Ui
{
    public static void Register(IServiceCollection services, App app)
    {
        services.AddSingleton(app);
        services.AddSingleton(new UiDispatcher(app.Dispatcher));
        services.AddSingleton<AppShutdown>();
        services.AddSingleton<StatusService>();
        services.AddSingleton<SignInFlow>();
        services.AddSingleton<ToastNotifier>();
        services.AddSingleton<ApprovalPresenter>();
        services.AddSingleton<OverviewViewModel>();
        services.AddSingleton<SitesViewModel>();
        services.AddSingleton<LogViewModel>();
        services.AddSingleton<BrowserViewModel>();
        services.AddSingleton<ToolsViewModel>();
        services.AddSingleton<ClientsViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<WindowService>();
        services.AddSingleton<IWindowService>(sp => sp.GetRequiredService<WindowService>());
        // Overview links to other pages, but the window needs the Overview first: resolve the window lazily.
        services.AddSingleton(sp => new Lazy<IWindowService>(sp.GetRequiredService<IWindowService>));
        services.AddSingleton<TrayViewModel>();
        services.AddSingleton<TrayIconHost>();
    }

    /// <summary>Shows the tray, starts the approval dialogs and listens for a second start.</summary>
    /// <param name="firstStart">Started by the user (not by the bridge or autostart): open the window.</param>
    public static IDisposable Start(IServiceProvider services, EventWaitHandle showSignal, bool firstStart)
    {
        var tray = services.GetRequiredService<TrayIconHost>();
        tray.Show();
        _ = services.GetRequiredService<ApprovalPresenter>();
        var windows = services.GetRequiredService<IWindowService>();
        var registration = ThreadPool.RegisterWaitForSingleObject(showSignal, (_, _) => windows.Show(PageKey.Overview), null, Timeout.Infinite, executeOnlyOnce: false);
        if (firstStart)
        {
            var environment = services.GetRequiredService<Hosting.ManagerEnvironment>();
            windows.Show(environment.FirstStart ? PageKey.Clients : PageKey.Overview);
        }

        var shutdown = services.GetRequiredService<AppShutdown>();
        return new Stop(() =>
        {
            registration.Unregister(null);
            services.GetRequiredService<ApprovalPresenter>().Dispose();
            services.GetRequiredService<ToastNotifier>().Dispose();
            services.GetRequiredService<WindowService>().Close();
            tray.Dispose();
        });
    }

    private sealed class Stop(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }
}
