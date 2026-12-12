## MODIFIED Requirements

### Requirement: Overview
The Overview SHALL show browser status, active clients, calls today, waiting approvals, blocked calls today, the most
used sites with their mode, the number of new sites, and "Pause access". It SHALL list all supported MCP clients
(Claude Code, Claude Desktop, GitHub Copilot CLI, VS Code / Copilot, OpenCode) with "active", "set up" or "not set up"
and the link "Connect" to the MCP clients page.

#### Scenario: New sites hint
- **WHEN** three sites have no rule
- **THEN** the Overview shows "3 new sites – decide" linking to the Sites page

#### Scenario: Client list
- **WHEN** Claude Code is connected, VS Code is set up but not connected and the other clients have no entry
- **THEN** Claude Code shows "active", VS Code / Copilot shows "set up" and the others show "not set up"

## ADDED Requirements

### Requirement: MCP clients page
The page SHALL show "Connect MCP clients", the note that each client starts `IntranetMcp.exe --stdio` itself and
sign-ins stay in the browser profile of the user account, the program path with the note that it stays the same after
updates (portable version: that the server must be added again after moving the folder) and "Copy path", and one card per
tool: Claude, GitHub Copilot, OpenCode.

#### Scenario: Path shown
- **WHEN** the app runs from the installed location
- **THEN** the path `%LOCALAPPDATA%\IntranetMcp\current\IntranetMcp.exe` is shown with a copy button

#### Scenario: Copy prompt
- **WHEN** the user clicks "Copy prompt" on the OpenCode side while the prompt is folded
- **THEN** the full OpenCode setup prompt is on the clipboard

### Requirement: CLI and Desktop toggle
Each tool card SHALL have a toggle between its command-line and desktop side ("Claude Code | Claude Desktop", "Copilot
CLI | VS Code", "OpenCode | OpenCode Desktop") with a status dot on each side. It SHALL start on the command-line side
and show one side at a time.

#### Scenario: Toggle side
- **WHEN** the user clicks "Claude Desktop" on the Claude card
- **THEN** the card shows the Claude Desktop side with its status, entry and prompt

### Requirement: Content of a side
A side SHALL show its name, "CLI" or "Desktop", the status "set up"/"not set up"/"check", the location, the entry, the
actions, the section "Setup prompt" with its target, "Show prompt"/"Hide prompt" and "Copy prompt", and the test
question. The prompt text SHALL be folded by default.

#### Scenario: Unfold prompt
- **WHEN** the user clicks "Show prompt"
- **THEN** the prompt text is shown and the button reads "Hide prompt"
