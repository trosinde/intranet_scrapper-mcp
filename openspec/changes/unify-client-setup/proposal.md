## Why

The page "MCP clients" covers Claude Code, Claude Desktop, OpenCode and VS Code, but not GitHub Copilot CLI. It shows
tools and their command-line and desktop variants as four unrelated cards, hides the text of the setup prompt and
supports OpenCode only under Windows.

The OpenCode entry is always written directly under `mcp`. Since 2.x OpenCode keeps servers under `mcp` → `servers`, so
the Manager writes the entry to the wrong level of a 2.x file.

All MCP servers of the family (AzDO, SonarQube, Dependency-Track, Polarion, Intranet, Outlook) get the same client page.
AzDO MCP v2.8.0 (change `unify-client-setup`) is the template; this change takes over its texts, states and behaviour.

## What Changes

- **Three tool cards** – Claude, GitHub Copilot, OpenCode – each with a toggle between its command-line and desktop
  variant: "Claude Code | Claude Desktop", "Copilot CLI | VS Code", "OpenCode | OpenCode Desktop". The card shows one
  side at a time and starts on the command-line side; each half of the toggle carries a status dot.
- **GitHub Copilot CLI** (new): entry in `%USERPROFILE%\.copilot\mcp-config.json` under `mcpServers`, command
  `copilot mcp add intranet -- "<exe>" --stdio`, detection, setup prompt.
- **OpenCode 1.x and 2.x**: the Manager writes into the level the existing file uses (`mcp` or `mcp` → `servers`) and
  shows the detected format; "check" means the entry exists on both levels.
- **OpenCode in WSL**: the OpenCode side has a switch "Windows | WSL"; for WSL it shows the entry with the `/mnt/c/…`
  path and a prompt for `~/.config/opencode/opencode.json`. The Manager does not write into WSL.
- **OpenCode Desktop**: no configuration of its own; the side explains that it uses the configuration of the OpenCode
  server it connects to and mirrors its status.
- **Setup prompt folded**: "Show prompt" / "Hide prompt" unfolds the text; "Copy prompt" works while folded.
- **Test question** on each side replaces the list "Try it".
- **Overview** lists all clients with "active", "set up" or "not set up".
- **BREAKING** – as in AzDO MCP (owner decision 2026-12-12, decision 0011):
  - Claude Code is registered with "Run" (`claude mcp add`) instead of writing `~/.claude.json`.
  - "Remove" and "Copy configuration" are gone.
  - The state "Program folder moved – register again" is gone; the page says for the portable version that the server
    must be added again after moving the folder.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `client-setup`: supported clients, Copilot CLI, OpenCode format and WSL, prompts, test question; removing entries and
  the moved-folder state are removed.
- `manager-ui`: page "MCP clients", client list on the Overview.

## Impact

- `IntranetMcp.Core/Clients`: `ClientSetup.cs`, new page model `ClientsPage.cs` (testable without WPF); Core references
  the already shipped package `CommunityToolkit.Mvvm`. No new package.
- `IntranetMcp.Manager/Pages`: `ClientsViewModel.cs`, `ClientsView.xaml`, Overview.
- Tests, manual (manager, getting-started, installation, troubleshooting), README, screenshots.
- No change to the server or the tools.

## Out of scope

- Removing entries from client files.
- Running `copilot mcp add` from the Manager: the command is copied or the file is written directly.
- Writing into the WSL file system.
