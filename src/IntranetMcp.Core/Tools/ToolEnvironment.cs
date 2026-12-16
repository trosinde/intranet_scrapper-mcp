using IntranetMcp.Core.Access;
using IntranetMcp.Core.Browsing;
using IntranetMcp.Core.Configuration;
using IntranetMcp.Core.Content;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Core.Tools;

/// <summary>What every tool needs: the browser, the access decisions, the settings and the document readers.</summary>
public sealed class ToolEnvironment(
    IBrowser browser,
    AccessController access,
    Func<AppSettings> settings,
    IReadOnlyList<IDocumentTextExtractor> extractors,
    TimeProvider time)
{
    public IBrowser Browser { get; } = browser;

    public AccessController Access { get; } = access;

    public AppSettings Settings => settings();

    public IReadOnlyList<IDocumentTextExtractor> Extractors { get; } = extractors;

    public TimeProvider Time { get; } = time;

    /// <summary>Plans of dry-run deletes (sharepoint-write spec).</summary>
    public SharePoint.DeletePlanStore DeletePlans { get; } = new(time);

    public SiteRuleSet Rules => Access.Rules;

    /// <summary>
    /// Raised with the requested URL when a navigation ended on a sign-in host (site-access spec: session expired):
    /// the tray turns yellow and the sign-in window starts there.
    /// </summary>
    public event EventHandler<Uri>? SignInNeeded;

    internal void RaiseSignInNeeded(Uri url) => SignInNeeded?.Invoke(this, url);
}

/// <summary>
/// The call that is running on this async flow: set by the <see cref="ToolGate"/> before the tool method runs, read
/// by the tool for its navigation guard and the URL to log.
/// </summary>
internal sealed class CallScope(string client, string tool, NavigationGuard guard)
{
    private static readonly AsyncLocal<CallScope?> CurrentScope = new();

    public static CallScope? Current
    {
        get => CurrentScope.Value;
        set => CurrentScope.Value = value;
    }

    public string Client { get; } = client;

    public string Tool { get; } = tool;

    public NavigationGuard Guard { get; } = guard;

    /// <summary>The URL for the log; the search tool sets its template URL so the search words are not logged.</summary>
    public Uri? LoggedUrl { get; set; }

    /// <summary>The user approved a write in the dialog; the log shows "approved".</summary>
    public bool WriteApproved { get; set; }
}
