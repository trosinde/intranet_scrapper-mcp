# manager-ui Specification

## Purpose
The main window of Intranet MCP Manager with the pages Overview, Sites, Log, Browser, Tools, MCP clients and Settings.

## Requirements

### Requirement: Main window and navigation
The main window SHALL have the pages Overview, Sites, Log, Browser, Tools, MCP clients and Settings, a footer
"User installation · no admin" and the version. Closing the window SHALL hide it to the tray. All texts SHALL be
English.

#### Scenario: Close
- **WHEN** the user closes the main window
- **THEN** the manager keeps running in the tray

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

### Requirement: Sites page
The Sites page SHALL show the default for sites without a rule, "Add rule" (pattern, mode, label), "Test a URL", the
"New sites" list and the rule table (pattern, mode as Allowed / Ask / Blocked switch in green / yellow / red, label,
search, calls 30 days, last call, source) with "Sign in…", edit and delete. Import and export as JSON SHALL be offered.

#### Scenario: Change mode in the table
- **WHEN** the user switches `wiki.example.local` from Allowed to Ask
- **THEN** the change is saved immediately and applies to the next call

### Requirement: Log page
The Log page SHALL show the records with the columns time, client, tool, site and path, result, rule, now; filters as
in `audit-log`; "Set rule" per row and for selected rows; and "Sign in…" for the selected row.

#### Scenario: Live update
- **WHEN** a call finishes while the Log page is open
- **THEN** the row appears at the top without reloading

#### Scenario: Sign in from the log
- **WHEN** the user selects a row with `partner.example.com/reports?…` and clicks "Sign in…"
- **THEN** the sign-in window opens at `https://partner.example.com/reports`

### Requirement: Browser page
The Browser page SHALL show Edge version and status, sign-in state, "Sign in…", "Show browser while working", "Windows
sign-in for" with the warning that its entries replace the Windows intranet zone, sign-in hosts, page timeout, parallel
tabs, idle close and "Clear sign-ins and cookies".

#### Scenario: Status
- **WHEN** the browser is running headless
- **THEN** the page shows "Running · invisible · 2 tabs open"

### Requirement: Tools page
The Tools page SHALL list the groups and tools with Allowed / Ask / Blocked, the approval timeout and the session
exceptions with "Revoke".

#### Scenario: Revoke session exception
- **WHEN** the user revokes "Allowed for this session: jira.example.local"
- **THEN** the next call to that site follows its rule again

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
