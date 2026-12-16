using Microsoft.Extensions.Logging;
using Microsoft.Toolkit.Uwp.Notifications;
using IntranetMcp.Core.Access;

namespace IntranetMcp.Manager.Approvals;

/// <summary>
/// Windows toast with "Allow once", "Deny" and "Open" (approval-flow spec: toast when the window is not in front).
/// A second way to answer: if Windows suppresses toasts (Do not disturb), the dialog still decides.
/// </summary>
internal sealed partial class ToastNotifier(ILogger<ToastNotifier> logger) : IDisposable
{
    private const string Group = "approvals";
    private readonly Lock _gate = new();
    private bool _subscribed;

    /// <summary>Raised on a background thread: prompt id and choice.</summary>
    public event EventHandler<ToastAnswer>? Answered;

    /// <summary>Raised when "Open" or the toast body is clicked: the dialog comes to the front.</summary>
    public event EventHandler<Guid>? Opened;

    public void Show(ApprovalPrompt prompt)
    {
        ArgumentNullException.ThrowIfNull(prompt);
        try
        {
            // The library registers this exe under HKCU (AUMID and COM activator) on first use.
            Subscribe();
            var id = prompt.Id.ToString("N");
            new ToastContentBuilder()
                .AddArgument("id", id)
                .AddText(prompt.Write is { } write ? $"{prompt.First.Client} wants to change SharePoint: {write.Summary}" : $"{prompt.First.Client} wants to read {prompt.CountText}")
                .AddText(Core.Sites.HostNames.Display(prompt.First.Url) + prompt.First.Url.AbsolutePath)
                .AddButton(new ToastButton().SetContent("Allow once").AddArgument("id", id).AddArgument("action", "allow").SetBackgroundActivation())
                .AddButton(new ToastButton().SetContent("Deny").AddArgument("id", id).AddArgument("action", "deny").SetBackgroundActivation())
                .AddButton(new ToastButton().SetContent("Open").AddArgument("id", id).AddArgument("action", "open").SetBackgroundActivation())
                .Show(toast =>
                {
                    toast.Tag = Tag(prompt.Id);
                    toast.Group = Group;
                    toast.ExpirationTime = prompt.Expires;
                });
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException)
        {
            LogToastFailed(logger, ex);
        }
    }

    public void Remove(Guid id)
    {
        if (!_subscribed)
        {
            return;
        }

        try
        {
            ToastNotificationManagerCompat.History.Remove(Tag(id), Group);
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.Runtime.InteropServices.COMException or UnauthorizedAccessException or ArgumentException)
        {
            LogToastFailed(logger, ex);
        }
    }

    public void Dispose()
    {
        if (_subscribed)
        {
            ToastNotificationManagerCompat.OnActivated -= OnActivated;
        }
    }

    private void Subscribe()
    {
        lock (_gate)
        {
            if (!_subscribed)
            {
                ToastNotificationManagerCompat.OnActivated += OnActivated;
                _subscribed = true;
            }
        }
    }

    private void OnActivated(ToastNotificationActivatedEventArgsCompat e)
    {
        var args = ToastArguments.Parse(e.Argument);
        if (!args.TryGetValue("id", out var idText) || !Guid.TryParseExact(idText, "N", out var id))
        {
            return;
        }

        if (!args.TryGetValue("action", out var action) || action == "open")
        {
            Opened?.Invoke(this, id);
        }
        else
        {
            Answered?.Invoke(this, new ToastAnswer(id, action == "allow" ? ApprovalChoice.AllowOnce : ApprovalChoice.Deny));
        }
    }

    /// <summary>Tags are limited to 16 characters.</summary>
    private static string Tag(Guid id) => id.ToString("N")[..16];

    [LoggerMessage(Level = LogLevel.Warning, Message = "Toast could not be shown or removed")]
    private static partial void LogToastFailed(ILogger logger, Exception exception);
}

internal sealed record ToastAnswer(Guid Id, ApprovalChoice Choice);
