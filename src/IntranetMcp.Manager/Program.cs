using System.Windows;
using IntranetMcp.Core;
using IntranetMcp.Core.Autostart;
using IntranetMcp.Core.Hosting;
using IntranetMcp.Manager.Hosting;
using IntranetMcp.Manager.Platform;
using Microsoft.Extensions.Hosting;
using Serilog;
using Velopack;

namespace IntranetMcp.Manager;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        // Velopack must run first: during install, update and uninstall it starts the exe with its own arguments,
        // runs the hook and exits before anything else happens. Uninstall removes the autostart entry of this copy.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
                new AutostartManager(new RegistryAutostartStore()).DisableIfPointsTo(Environment.ProcessPath!))
            .SetArgs(args)
            .Run();

        var sid = CurrentUser.Sid();
        var instance = InstanceName.FromEnvironment();

        // One manager per user (architecture spec: single instance). A second start asks the first to show its window.
        using var singleInstance = new Mutex(initiallyOwned: true, UserScope.ManagerMutexName(sid, instance), out var isFirst);
        using var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, UserScope.ManagerMutexName(sid, instance) + ".show");
        if (!isFirst && args.Contains(ProductInfo.RestartSwitch, StringComparer.OrdinalIgnoreCase))
        {
            isFirst = WaitForPrevious(singleInstance);
        }

        if (!isFirst)
        {
            if (!InTray(args))
            {
                showSignal.Set();
            }

            return 0;
        }

        var paths = AppPaths.ForCurrentUser();
        Log.Logger = ManagerLogging.Create(paths);
        try
        {
            Log.Information("Manager {Version} starting ({Reason})", McpSession.ServerVersion, StartReason(args));
            var app = new App();
            app.InitializeComponent();
            app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.DispatcherUnhandledException += (_, e) => Log.Fatal(e.Exception, "Unhandled exception on the UI thread");
            AppDomain.CurrentDomain.UnhandledException += (_, e) => Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception");

            using var host = ManagerHost.Build(sid, instance, paths, services => Shell.Ui.Register(services, app));
            host.Start();
            using var ui = Shell.Ui.Start(host.Services, showSignal, firstStart: !InTray(args));

            app.Run();

            Log.Information("Manager stopping");
            host.StopAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Manager stopped unexpectedly");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
            singleInstance.ReleaseMutex();
        }
    }

    /// <summary>Started by the bridge or the autostart: no window, only the tray.</summary>
    private static bool InTray(string[] args) =>
        args.Contains(ProductInfo.FromBridgeSwitch, StringComparer.OrdinalIgnoreCase) || args.Contains(ProductInfo.AutostartSwitch, StringComparer.OrdinalIgnoreCase);

    private static bool WaitForPrevious(Mutex mutex)
    {
        try
        {
            return mutex.WaitOne(TimeSpan.FromSeconds(30));
        }
        catch (AbandonedMutexException)
        {
            return true; // the old manager ended without releasing; the mutex is ours now
        }
    }

    private static string StartReason(string[] args) =>
        args.Contains(ProductInfo.AutostartSwitch, StringComparer.OrdinalIgnoreCase) ? "autostart"
        : args.Contains(ProductInfo.FromBridgeSwitch, StringComparer.OrdinalIgnoreCase) ? "started by bridge"
        : args.Contains(ProductInfo.RestartSwitch, StringComparer.OrdinalIgnoreCase) ? "restart"
        : "started by user";
}
