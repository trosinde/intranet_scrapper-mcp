# architecture Specification

## Purpose
Process layout of Intranet MCP: the tray manager owns browser, rules, approvals and log; IntranetMcp.exe bridges each MCP client over stdio to it through a per-user named pipe.

## Requirements

### Requirement: Two executables
The product SHALL consist of `IntranetMcpManager.exe` (WPF tray app that hosts the MCP tools, site rules, approvals,
log and the browser) and `IntranetMcp.exe` (console bridge that MCP clients start with `--stdio`). The bridge SHALL
relay JSON-RPC between stdio and the manager and write diagnostics only to stderr.

#### Scenario: Client starts the bridge
- **WHEN** Claude Code starts `IntranetMcp.exe --stdio` and the manager is running
- **THEN** `initialize` and `tools/list` are answered by the manager through the bridge

### Requirement: Manager starts on demand
If the manager is not running, the bridge SHALL start it and wait up to 15 s for its pipe; if that fails it SHALL
answer every request with "Intranet MCP Manager could not be started".

#### Scenario: Manager closed
- **WHEN** the manager is not running and a client starts the bridge
- **THEN** the manager starts in the tray and the call succeeds

### Requirement: Local user-only pipe
Bridge and manager SHALL communicate over a named pipe whose name contains the user's SID and whose ACL allows only the
current user. No network port SHALL be opened.

#### Scenario: Other user
- **WHEN** a process of another Windows user opens the pipe
- **THEN** access is denied

### Requirement: Single instance
Only one manager SHALL run per user; a second start SHALL bring the existing window to the front and exit.

#### Scenario: Second start
- **WHEN** the user starts the manager twice
- **THEN** one tray icon exists and the main window is shown

### Requirement: Folders
The app SHALL write only to `%LOCALAPPDATA%\IntranetMcpData\` (settings, rules, log, browser profile) and HKCU
(autostart). The install root `%LOCALAPPDATA%\IntranetMcp\` SHALL never be written by the app. `INTRANETMCP_DATA`
SHALL override the data folder (tests).

#### Scenario: Uninstall keeps data
- **WHEN** the user uninstalls with the setup
- **THEN** `%LOCALAPPDATA%\IntranetMcpData\` still exists

### Requirement: Browser behind an interface
Core SHALL define `IBrowser` and contain no Playwright or Windows dependency; `IntranetMcp.Browser` SHALL implement it
with Playwright and `IntranetMcp.Fake` with in-memory pages for tests. The fake SHALL NOT ship.

#### Scenario: Contract tests
- **WHEN** the contract tests run against the fake
- **THEN** they pass without Edge
