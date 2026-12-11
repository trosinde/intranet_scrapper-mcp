using IntranetMcp.Core.Access;
using IntranetMcp.Manager.Platform;
using IntranetMcp.Manager.Shell;

namespace IntranetMcp.Manager.Approvals;

/// <summary>
/// Keeps one dialog per waiting prompt in line with the <see cref="ApprovalBroker"/>: opens dialogs (plus a toast when
/// the main window is not in front), updates their count and closes those settled elsewhere (toast, timeout, scope).
/// </summary>
internal sealed class ApprovalPresenter : IDisposable
{
    private readonly ApprovalBroker _broker;
    private readonly ToastNotifier _toast;
    private readonly IWindowService _windows;
    private readonly UiDispatcher _ui;
    private readonly TimeProvider _time;
    private readonly Dictionary<Guid, ApprovalWindow> _open = [];

    public ApprovalPresenter(ApprovalBroker broker, ToastNotifier toast, IWindowService windows, UiDispatcher ui, TimeProvider time)
    {
        _broker = broker;
        _toast = toast;
        _windows = windows;
        _ui = ui;
        _time = time;
        broker.Changed += OnChanged;
        toast.Answered += (_, a) => _broker.Answer(a.Id, a.Choice);
        toast.Opened += (_, id) => _ui.Post(() =>
        {
            if (_open.TryGetValue(id, out var window))
            {
                Front(window);
            }
        });
    }

    /// <summary>Tray "Show waiting approvals".</summary>
    public void ShowAll() => _ui.Post(() =>
    {
        foreach (var window in _open.Values)
        {
            Front(window);
        }
    });

    public void Dispose()
    {
        _broker.Changed -= OnChanged;
        _broker.DenyAll();
    }

    private void OnChanged(object? sender, EventArgs e) => _ui.Post(Sync);

    private void Sync()
    {
        var pending = _broker.Pending;
        foreach (var id in _open.Keys.Where(id => pending.All(p => p.Id != id)).ToList())
        {
            _open[id].CloseSettled();
            _open.Remove(id);
            _toast.Remove(id);
        }

        foreach (var prompt in pending)
        {
            if (_open.TryGetValue(prompt.Id, out var window))
            {
                window.ViewModel.Prompt = prompt;
                continue;
            }

            var showToast = !_windows.IsActive;
            window = new ApprovalWindow(new ApprovalViewModel(prompt, _broker, _time));
            window.Closed += (_, _) => _open.Remove(prompt.Id);
            _open[prompt.Id] = window;
            window.Show();
            if (showToast)
            {
                _toast.Show(prompt);
            }
        }
    }

    private static void Front(ApprovalWindow window)
    {
        window.Show();
        window.Activate();
    }
}
