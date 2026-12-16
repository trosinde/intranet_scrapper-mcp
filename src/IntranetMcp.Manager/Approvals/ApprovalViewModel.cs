using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Access;
using IntranetMcp.Core.Sites;

namespace IntranetMcp.Manager.Approvals;

/// <summary>One approval dialog: one site with every call waiting for it (approval-flow spec).</summary>
internal sealed partial class ApprovalViewModel : ObservableObject
{
    private readonly ApprovalBroker _broker;
    private readonly TimeProvider _time;

    public ApprovalViewModel(ApprovalPrompt prompt, ApprovalBroker broker, TimeProvider time)
    {
        _broker = broker;
        _time = time;
        Prompt = prompt;
        Scope = prompt.Scopes.FirstOrDefault(s => s.Kind == ScopeKind.Site) ?? (prompt.Scopes.Count > 0 ? prompt.Scopes[0] : null);
    }

    /// <summary>Raised after an answer was given; the window closes.</summary>
    public event EventHandler? Closed;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Headline), nameof(CountText), nameof(Others), nameof(Write), nameof(WriteDetails), nameof(ReadOnlyChoices))]
    public partial ApprovalPrompt Prompt { get; set; }

    [ObservableProperty]
    public partial RuleScope? Scope { get; set; }

    public Guid Id => Prompt.Id;

    public WriteApproval? Write => Prompt.Write;

    public string Headline => Write is { } w ? $"{Prompt.First.Client} wants to change SharePoint: {w.Summary}" : $"{Prompt.First.Client} wants to read a page";

    /// <summary>What a write call changes, one line per file or link; empty for reads.</summary>
    public string WriteDetails => Write is { } w ? string.Join(Environment.NewLine, w.Details) : string.Empty;

    /// <summary>Write prompts only offer Allow once and Deny; nothing is remembered.</summary>
    public Visibility ReadOnlyChoices => Write is null ? Visibility.Visible : Visibility.Collapsed;

    public string Tool => Prompt.First.Tool;

    /// <summary>URL split so the host can be emphasised.</summary>
    public string UrlStart => $"{Prompt.First.Url.Scheme}://";

    public string UrlHost => Core.Sites.HostNames.Display(Prompt.First.Url);

    public string UrlRest => Prompt.First.Url.PathAndQuery + Prompt.First.Url.Fragment;

    public string? RedirectFrom => Prompt.First.RedirectFrom?.AbsoluteUri;

    public string Reason => Prompt.First.Reason;

    public string CountText => Prompt.CountText;

    /// <summary>"and 2 more pages of this site" or empty.</summary>
    public string Others => Prompt.Count > 1 ? $"and {Prompt.Count - 1} more {(Prompt.Count == 2 ? "page" : "pages")} of this site" : string.Empty;

    public IReadOnlyList<RuleScope> Scopes => Prompt.Scopes;

    public string Remaining
    {
        get
        {
            var left = Prompt.Expires - _time.GetUtcNow();
            return left <= TimeSpan.Zero ? "Denied in a moment" : $"No answer denies in {(int)Math.Ceiling(left.TotalSeconds)} s";
        }
    }

    public void Tick() => OnPropertyChanged(nameof(Remaining));

    public static string ScopeText(RuleScope scope) => scope.Kind switch
    {
        ScopeKind.Page => $"This page: {scope.Pattern}",
        ScopeKind.Path => $"Path: {scope.Pattern}",
        ScopeKind.Site => $"Site: {scope.Pattern}",
        _ => $"Domain: {scope.Pattern}",
    };

    [RelayCommand]
    private void AllowOnce() => Answer(ApprovalChoice.AllowOnce);

    [RelayCommand]
    private void Deny() => Answer(ApprovalChoice.Deny);

    [RelayCommand]
    private void AllowForSession() => Answer(ApprovalChoice.AllowForSession);

    [RelayCommand]
    private void AlwaysAllow() => Answer(ApprovalChoice.AlwaysAllow);

    [RelayCommand]
    private void AlwaysBlock() => Answer(ApprovalChoice.AlwaysBlock);

    /// <summary>The window was closed without an answer: deny, the window is closing already.</summary>
    public void DenyOnClose() => _broker.Answer(Prompt.Id, ApprovalChoice.Deny);

    private void Answer(ApprovalChoice choice)
    {
        _broker.Answer(Prompt.Id, choice, choice is ApprovalChoice.AllowOnce or ApprovalChoice.Deny ? null : Scope?.Pattern);
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
