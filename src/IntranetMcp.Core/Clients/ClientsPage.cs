using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IntranetMcp.Core.Hosting;

namespace IntranetMcp.Core.Clients;

/// <summary>What the page needs from Windows: clipboard, message boxes, folder dialog.</summary>
public interface IClientDialogs
{
    void CopyText(string text);

    void ShowInfo(string title, string message);

    void ShowError(string title, string message);

    /// <summary>The chosen folder; null when the user cancels.</summary>
    string? PickFolder(string title);
}

/// <summary>Status label of a client: text plus colour.</summary>
public sealed record ClientStatus(string Text, Tone Tone);

public sealed record ClientAction(string Text, ICommand Command, bool IsPrimary = false);

/// <summary>One side of a tool card: the command-line or the desktop variant of a tool.</summary>
public sealed partial class ClientCard(ClientKind? kind, string name, bool isDesktop) : ObservableObject
{
    /// <summary>The client this side configures; null for OpenCode Desktop, which has no configuration of its own.</summary>
    public ClientKind? Kind => kind;

    public string Name => name;

    public string Badge => isDesktop ? "Desktop" : "CLI";

    [ObservableProperty]
    public partial ClientStatus Status { get; set; } = new("not set up", Tone.Neutral);

    /// <summary>Hint when the side needs attention (file faulty, entry twice, CLI missing).</summary>
    [ObservableProperty]
    public partial string? Warning { get; set; }

    /// <summary>True for OpenCode Desktop: no entry, no prompt, only status and explanation.</summary>
    public bool IsInfoOnly => kind is null;

    public bool HasPrompt => !IsInfoOnly;

    /// <summary>OpenCode only: the switch "Windows | WSL".</summary>
    public bool HasPlatformSwitch { get; init; }

    /// <summary>OpenCode only: show the WSL variant (entry with /mnt/… path, WSL prompt).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsWindows), nameof(Location), nameof(Snippet), nameof(Prompt), nameof(Actions))]
    public partial bool IsWsl { get; set; }

    public bool IsWindows => !IsWsl;

    public required string WindowsLocation { get; init; }

    public string WslLocation { get; init; } = "";

    public string Location => IsWsl ? WslLocation : WindowsLocation;

    public string? WindowsSnippet { get; init; }

    public string? WslSnippet { get; init; }

    /// <summary>Command or JSON entry; null when the side has none.</summary>
    public string? Snippet => IsWsl ? WslSnippet : WindowsSnippet;

    public string WindowsPrompt { get; init; } = "";

    public string WslPrompt { get; init; } = "";

    public string Prompt => IsWsl ? WslPrompt : WindowsPrompt;

    public string PromptTarget { get; init; } = "";

    public string TestQuestion { get; init; } = "";

    /// <summary>Copies the full prompt, folded or not.</summary>
    public ICommand? CopyPromptCommand { get; internal set; }

    /// <summary>The prompt text is folded by default.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PromptToggleText))]
    public partial bool IsPromptOpen { get; set; }

    public string PromptToggleText => IsPromptOpen ? "Hide prompt" : "Show prompt";

    public IReadOnlyList<ClientAction> WindowsActions { get; init; } = [];

    public IReadOnlyList<ClientAction> WslActions { get; init; } = [];

    public IReadOnlyList<ClientAction> Actions => IsWsl ? WslActions : WindowsActions;

    [RelayCommand]
    private void TogglePrompt() => IsPromptOpen = !IsPromptOpen;

    [RelayCommand]
    private void ShowWindows() => IsWsl = false;

    [RelayCommand]
    private void ShowWsl() => IsWsl = true;
}

/// <summary>One tool (Claude, GitHub Copilot, OpenCode) with a toggle between its CLI and desktop side.</summary>
public sealed partial class ToolCard(string name, ClientCard cli, ClientCard desktop) : ObservableObject
{
    public string Name => name;

    public ClientCard Cli => cli;

    public ClientCard Desktop => desktop;

    /// <summary>False: the command-line side is shown (default).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCli), nameof(Active))]
    public partial bool IsDesktop { get; set; }

    public bool IsCli => !IsDesktop;

    public ClientCard Active => IsDesktop ? Desktop : Cli;

    [RelayCommand]
    private void ShowCli() => IsDesktop = false;

    [RelayCommand]
    private void ShowDesktop() => IsDesktop = true;
}

/// <summary>
/// Page "Connect MCP clients" without WPF (manager-ui spec), same texts, states and behaviour as AzDO MCP.
/// </summary>
public sealed class ClientsPage
{
    public const string ServerCommand = $"{ProductInfo.BridgeExeName} {ProductInfo.StdioSwitch}";
    public const string Intro = "Pick CLI or Desktop per tool and copy the setup prompt into it – the tool adds the server to its own configuration. Sign-ins stay in the browser profile of your user account, never in a client configuration.";
    public const string PathNote = "The path stays the same after updates. Every change makes a backup of the client file first.";
    public const string PortablePathNote = "Portable: the path changes when the folder is moved – then add the server again. Every change makes a backup of the client file first.";
    public const string OpenCodeDesktopText = "No config of its own: uses the configuration of the OpenCode server it connects to (Windows or WSL).";

    private readonly ClientSetupService _setup;
    private readonly IClientDialogs _dialogs;
    private readonly bool _installed;
    private readonly ClientCard _openCode;
    private readonly ClientCard _openCodeDesktop;

    public ClientsPage(ClientSetupService setup, IClientDialogs dialogs, bool installed)
    {
        ArgumentNullException.ThrowIfNull(setup);
        ArgumentNullException.ThrowIfNull(dialogs);
        _setup = setup;
        _dialogs = dialogs;
        _installed = installed;

        const string name = ClientSetupService.ServerName;
        const string stdio = ProductInfo.StdioSwitch;
        var exe = setup.ExePath.Replace("\\", "\\\\", StringComparison.Ordinal);

        var claudeCode = Side(ClientKind.ClaudeCode, "Claude Code", false,
            "User scope · registered with the claude command line",
            setup.ClaudeCodeCommand,
            new("Run", new AsyncRelayCommand(RunClaudeCodeAsync), true),
            new("Copy command", Copy(setup.ClaudeCodeCommand)));
        var claudeDesktop = Side(ClientKind.ClaudeDesktop, "Claude Desktop", true,
            $"{setup.ClaudeDesktopConfig} · “mcpServers”",
            $"\"{name}\": {{ \"command\": \"{exe}\", \"args\": [\"{stdio}\"] }}",
            new ClientAction("Write to config", Write(setup.WriteClaudeDesktop), true));
        var copilotCli = Side(ClientKind.CopilotCli, "Copilot CLI", false,
            $"{setup.CopilotCliConfig} · “mcpServers”",
            setup.CopilotCliCommand,
            new("Write to config", Write(setup.WriteCopilotCli), true),
            new("Copy command", Copy(setup.CopilotCliCommand)));
        var vsCode = Side(ClientKind.VsCode, "VS Code", true,
            $"{setup.VsCodeUserConfig} · “servers”",
            $"\"{name}\": {{ \"type\": \"stdio\", \"command\": \"{exe}\", \"args\": [\"{stdio}\"] }}",
            new("User mcp.json", Write(() => setup.WriteVsCode()), true),
            new("Workspace .vscode/mcp.json …", new RelayCommand(WriteWorkspace)));

        var windowsJson = $"\"{name}\": {{ \"type\": \"local\", \"command\": [\"{exe}\", \"{stdio}\"], \"enabled\": true }}";
        var wslJson = $"\"{name}\": " + setup.OpenCodeWslEntry().ToJsonString();
        _openCode = new ClientCard(ClientKind.OpenCode, "OpenCode", false)
        {
            HasPlatformSwitch = true,
            WindowsLocation = setup.OpenCodeConfig,
            WslLocation = ClientSetupService.OpenCodeWslConfig + " (in WSL) · the Manager cannot write into WSL",
            WindowsSnippet = windowsJson,
            WslSnippet = wslJson,
            WindowsPrompt = setup.Prompt(ClientKind.OpenCode),
            WslPrompt = setup.OpenCodeWslPrompt(),
            PromptTarget = ClientSetupService.PromptTarget(ClientKind.OpenCode),
            TestQuestion = ClientSetupService.TestQuestion,
            WindowsActions = [new("Write to config", Write(setup.WriteOpenCode), true), new("Copy JSON", Copy(windowsJson))],
            WslActions = [new("Copy JSON", Copy(wslJson), true)],
        };
        _openCodeDesktop = new ClientCard(null, "OpenCode Desktop", true)
        {
            WindowsLocation = OpenCodeDesktopText,
            WindowsActions = [new("Copy config path", new RelayCommand(() => dialogs.CopyText(setup.OpenCodeConfig)))],
        };

        Tools =
        [
            new ToolCard("Claude", claudeCode, claudeDesktop),
            new ToolCard("GitHub Copilot", copilotCli, vsCode),
            new ToolCard("OpenCode", _openCode, _openCodeDesktop),
        ];
        Cards = [claudeCode, claudeDesktop, copilotCli, vsCode, _openCode];
        foreach (var card in Cards)
        {
            card.CopyPromptCommand = new RelayCommand(() => dialogs.CopyText(card.Prompt));
        }

        // The status depends on "Windows | WSL".
        _openCode.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ClientCard.IsWsl))
            {
                Refresh();
            }
        };
        CopyPathCommand = Copy(setup.ExePath);
        Refresh();
    }

    /// <summary>The three tool cards shown on the page.</summary>
    public IReadOnlyList<ToolCard> Tools { get; }

    /// <summary>All sides that configure a client (without OpenCode Desktop), in page order.</summary>
    public IReadOnlyList<ClientCard> Cards { get; }

    public string PathNoteText => _installed ? PathNote : PortablePathNote;

    public string ExeDisplayPath => _setup.ExeDisplayPath;

    public ICommand CopyPathCommand { get; }

    /// <summary>Reads the client files again and updates the status of every side.</summary>
    public void Refresh()
    {
        foreach (var state in _setup.DetectAll())
        {
            var card = Cards.First(c => c.Kind == state.Kind);
            card.Status = StatusOf(card, state);
            card.Warning = state.Problem ?? state.Warning
                ?? (state.Kind == ClientKind.CopilotCli && _setup.FindCopilotCli() is null ? ClientSetupService.CopilotCliMissing : null);
        }

        _openCodeDesktop.Status = new("uses OpenCode config", _openCode.Status.Tone is Tone.Ok or Tone.Attention ? _openCode.Status.Tone : Tone.Neutral);
    }

    private static ClientStatus StatusOf(ClientCard card, ClientState state) =>
        card.IsWsl ? new("copy to set up", Tone.Neutral)
        : state.Problem is not null ? new("File faulty", Tone.Error)
        : state.Warning is not null ? new("check", Tone.Attention)
        : !state.IsConfigured ? new("not set up", Tone.Neutral)
        : new(state.Detail is null ? "set up" : $"set up · {state.Detail}", Tone.Ok);

    private ClientCard Side(ClientKind kind, string name, bool desktop, string location, string snippet, params ClientAction[] actions) =>
        new(kind, name, desktop)
        {
            WindowsLocation = location,
            WindowsSnippet = snippet,
            WindowsPrompt = _setup.Prompt(kind),
            PromptTarget = ClientSetupService.PromptTarget(kind),
            TestQuestion = ClientSetupService.TestQuestion,
            WindowsActions = actions,
        };

    private RelayCommand Copy(string text) => new(() => _dialogs.CopyText(text));

    private RelayCommand Write(Func<ClientWriteResult> write) => new(() => WriteAndReport(write));

    private void WriteAndReport(Func<ClientWriteResult> write)
    {
        try
        {
            var result = write();
            _dialogs.ShowInfo("Added", result.BackupPath is null
                ? $"Added to\n{result.Path}\n\nRestart the client so it loads the server."
                : $"Added to\n{result.Path}\n\nBackup: {Path.GetFileName(result.BackupPath)}\nRestart the client so it loads the server.");
        }
        catch (ClientConfigException ex)
        {
            _dialogs.ShowError("Not added", $"The file was not changed.\n{ex.Message}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError("Not added", ex.Message);
        }

        Refresh();
    }

    private void WriteWorkspace()
    {
        if (_dialogs.PickFolder("Choose workspace folder") is { } folder)
        {
            WriteAndReport(() => _setup.WriteVsCode(folder));
        }
    }

    private async Task RunClaudeCodeAsync()
    {
        // No ConfigureAwait(false): dialogs and status belong to the UI thread.
        try
        {
            var (ok, output) = await _setup.RunClaudeCodeAsync();
            if (ok)
            {
                _dialogs.ShowInfo("Claude Code", string.IsNullOrWhiteSpace(output) ? "Added." : output);
            }
            else
            {
                _dialogs.ShowError("Claude Code", output);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or IOException)
        {
            _dialogs.ShowError("Error", ex.Message);
        }

        Refresh();
    }
}

/// <summary>One client in the list on the Overview.</summary>
public sealed record ClientRow(ClientKind Kind, string Name, string Detail, ClientStatus Status)
{
    /// <summary>All supported clients: "active" when connected, else "set up" or "not set up".</summary>
    public static IReadOnlyList<ClientRow> List(IEnumerable<ClientState> states, IReadOnlyCollection<string> activeClients)
    {
        ArgumentNullException.ThrowIfNull(states);
        ArgumentNullException.ThrowIfNull(activeClients);
        return
        [
            .. states.Select(state =>
            {
                var name = state.Kind == ClientKind.VsCode ? "VS Code / Copilot" : state.Name;
                return activeClients.Any(c => ClientSetupService.Matches(state.Kind, c)) ? new ClientRow(state.Kind, name, "stdio · connected", new("active", Tone.Ok))
                    : state.IsConfigured ? new ClientRow(state.Kind, name, "set up · not connected", new("set up", Tone.Ok))
                    : new ClientRow(state.Kind, name, "not set up", new("not set up", Tone.Neutral));
            }),
        ];
    }
}
