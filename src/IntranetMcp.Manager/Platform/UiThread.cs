using System.Windows.Threading;

namespace IntranetMcp.Manager.Platform;

/// <summary>Moves work onto the WPF thread.</summary>
internal sealed class UiDispatcher(Dispatcher dispatcher)
{
    public void Post(Action action) => dispatcher.BeginInvoke(action);
}

/// <summary>Ends the WPF loop; <see cref="Program"/> then stops the host.</summary>
internal sealed class AppShutdown(App app)
{
    public void Request() => app.Dispatcher.BeginInvoke(app.Shutdown);
}
