## REMOVED Requirements

### Requirement: Register in MCP clients
**Reason**: Replaced by the requirements of the family's client page (AzDO MCP v2.8.0): supported clients, one
requirement per kind of client, backup, setup prompts. Removing an entry is no longer offered.
**Migration**: Existing entries `intranet` stay valid and are shown as "set up". Remove an entry with
`claude mcp remove --scope user intranet` or by deleting it from the client's configuration file.

### Requirement: Moved program folder
**Reason**: The family's client page has no such state; "check" is only used for an OpenCode entry on both levels.
**Migration**: The note next to the program path says for the portable version that the server must be added again after
the folder was moved.

## ADDED Requirements

### Requirement: Supported clients
The Manager SHALL support three tools, each with a command-line and a desktop variant: Claude (Claude Code, Claude
Desktop), GitHub Copilot (Copilot CLI, VS Code) and OpenCode (OpenCode, OpenCode Desktop). For Claude Code, Claude
Desktop, Copilot CLI, VS Code and OpenCode it SHALL detect whether an `intranet` entry pointing to `IntranetMcp.exe`
exists and show "set up" or "not set up".

#### Scenario: Detect existing entry
- **WHEN** `claude_desktop_config.json` contains a server entry pointing to `IntranetMcp.exe`
- **THEN** Claude Desktop shows "set up"

#### Scenario: Copilot CLI detected
- **WHEN** `%USERPROFILE%\.copilot\mcp-config.json` contains `mcpServers` → `intranet` pointing to `IntranetMcp.exe`
- **THEN** Copilot CLI shows "set up"

### Requirement: Server entry content
Every written entry SHALL use the server name `intranet`, the command
`%LOCALAPPDATA%\IntranetMcp\current\IntranetMcp.exe` (expanded) and the argument `--stdio`, and SHALL contain no
sign-in data, no intranet URL and no environment secret.

#### Scenario: No secrets in client config
- **WHEN** an entry is written for any client
- **THEN** the client file contains no sign-in data and no intranet URL

### Requirement: Claude Code
For Claude Code the Manager SHALL offer "Copy command" (`claude mcp add --scope user intranet -- "<exe>" --stdio`) and
"Run", which runs the command if the `claude` CLI is found.

#### Scenario: CLI missing
- **WHEN** "Run" is clicked and `claude` is not on PATH
- **THEN** the Manager says the CLI was not found and the command stays copyable

### Requirement: File-based clients
For Claude Desktop (`%APPDATA%\Claude\claude_desktop_config.json`), Copilot CLI
(`%USERPROFILE%\.copilot\mcp-config.json`), OpenCode (`%USERPROFILE%\.config\opencode\opencode.jsonc` or
`opencode.json`) and VS Code (user `%APPDATA%\Code\User\mcp.json` or workspace `.vscode\mcp.json`) the Manager SHALL
add or update only its own entry and keep all other content.

#### Scenario: Keep other servers
- **WHEN** the Claude Desktop config already lists other MCP servers
- **THEN** after writing they are unchanged and `intranet` is added

#### Scenario: JSONC comments kept
- **WHEN** `opencode.jsonc` contains comments
- **THEN** the comments are still present after writing

### Requirement: Backup before writing
Before changing a client file the Manager SHALL save a copy next to it named
`<file>.intranet-mcp-backup-<yyyyMMddHHmmss>`.

#### Scenario: Backup created
- **WHEN** an entry is written to an existing file
- **THEN** a backup with the original content exists

#### Scenario: Invalid client file
- **WHEN** the client file is not valid JSON
- **THEN** the Manager does not write and reports the parse error

### Requirement: Setup prompt per client
For Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode (Windows and WSL) the Manager SHALL provide a setup
prompt in English that a user can paste into an AI assistant. It SHALL name the server name `intranet`, the program
path, the client's config location and the exact entry, and SHALL tell the assistant to back up the file first, keep
all other content and write valid JSON.

#### Scenario: Claude Code prompt
- **WHEN** the Claude Code prompt is shown
- **THEN** it asks to run `claude mcp add --scope user intranet -- "<exe>" --stdio` and to check the result with
  `claude mcp list`

#### Scenario: Copilot CLI prompt
- **WHEN** the Copilot CLI prompt is shown
- **THEN** it asks to run `copilot mcp add intranet -- "<exe>" --stdio`, to replace an existing entry in
  `~/.copilot/mcp-config.json` and to check the result with `copilot mcp list`

#### Scenario: OpenCode prompt checks the version
- **WHEN** the OpenCode prompt is shown
- **THEN** it asks to run `opencode --version` first, names the entry `"intranet":
  {"type":"local","command":["<exe>","--stdio"],"enabled":true}`, puts it directly under “mcp” for OpenCode 1.x and
  under “mcp” → “servers” for 2.x, and tells the assistant not to move other servers between the two levels

#### Scenario: Claude Desktop prompt for an assistant with file access
- **WHEN** the Claude Desktop prompt is shown
- **THEN** it is marked "for an assistant with file access (e.g. Claude Code)" and names `claude_desktop_config.json`
  with the `mcpServers` entry

### Requirement: Prompt content rules
A setup prompt SHALL contain no sign-in data, no intranet URL and no site name, and SHALL tell the assistant not to
add or change tokens or headers.

#### Scenario: No secrets in prompts
- **WHEN** site rules for `wiki.example.local` are configured
- **THEN** none of the prompts contains `wiki.example.local` or sign-in data

### Requirement: Test question
Each side with a setup prompt SHALL show a test question for after the client restart with a placeholder address:
“Summarize https://wiki.example.local/display/LAB/Home.”

#### Scenario: Test question shown
- **WHEN** the Claude Code side is shown
- **THEN** it shows “Test question after the restart: “Summarize https://wiki.example.local/display/LAB/Home.””

### Requirement: GitHub Copilot CLI
For Copilot CLI the Manager SHALL offer "Write to config", which writes
`{"type":"local","command":"<exe>","args":["--stdio"],"tools":["*"]}` under `mcpServers` → `intranet` in
`%USERPROFILE%\.copilot\mcp-config.json`, and "Copy command" (`copilot mcp add intranet -- "<exe>" --stdio`). When
`copilot` is not on PATH the side SHALL say so; writing the file SHALL still work.

#### Scenario: Write without the CLI
- **WHEN** `copilot` is not on PATH and "Write to config" is clicked
- **THEN** the entry is written and the hint “Copilot CLI (“copilot”) not found on PATH – copy the command or write
  the file.” is shown

### Requirement: OpenCode configuration format
The Manager SHALL detect the OpenCode format from the existing file (2.x when `mcp` holds an object `servers`,
otherwise 1.x), write the entry on that level (1.x: `mcp` → `intranet`, 2.x: `mcp` → `servers` → `intranet`), never
move other servers, and show "set up · format 1.x" or "set up · format 2.x".

#### Scenario: 2.x file
- **WHEN** `opencode.json` contains `"mcp": { "servers": { "other": { … } } }` and the entry is written
- **THEN** `intranet` is added under `mcp` → `servers`, `other` is unchanged and the status is "set up · format 2.x"

### Requirement: OpenCode entry on both levels
When the `intranet` entry exists both under `mcp` and under `mcp` → `servers`, the OpenCode side SHALL show "check"
(yellow) with the hint ““intranet” is under “mcp” and under “mcp” → “servers” – keep one”.

#### Scenario: Entry on both levels
- **WHEN** `intranet` is under `mcp` and under `mcp` → `servers`
- **THEN** the OpenCode side shows "check" and the hint

### Requirement: OpenCode in WSL
The OpenCode side SHALL offer a switch "Windows | WSL". For WSL it SHALL show the entry with the program path as
`/mnt/<drive>/…`, the location `~/.config/opencode/opencode.json (in WSL)`, the status "copy to set up", only the
action "Copy JSON", and a WSL setup prompt; the Manager SHALL NOT write into WSL.

#### Scenario: WSL path
- **WHEN** the program path is `C:\Users\max.muster\AppData\Local\IntranetMcp\current\IntranetMcp.exe` and WSL is
  chosen
- **THEN** the entry uses `/mnt/c/Users/max.muster/AppData/Local/IntranetMcp/current/IntranetMcp.exe`

### Requirement: OpenCode Desktop
The OpenCode Desktop side SHALL show no entry and no prompt, but the text “No config of its own: uses the
configuration of the OpenCode server it connects to (Windows or WSL).” and the status of the OpenCode side.

#### Scenario: Desktop mirrors the CLI status
- **WHEN** OpenCode is set up
- **THEN** OpenCode Desktop shows "uses OpenCode config" in green
