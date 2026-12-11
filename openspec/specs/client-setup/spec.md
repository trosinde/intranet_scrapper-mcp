# client-setup Specification

## Purpose
Registering IntranetMcp.exe in MCP clients (Claude Code, Claude Desktop, OpenCode, VS Code) with a backup, only the entry `intranet`, and copyable configuration and setup prompts.

## Requirements

### Requirement: Register in MCP clients
The MCP clients page SHALL detect Claude Code, Claude Desktop, OpenCode and VS Code, show whether Intranet MCP is
registered, and register or remove it (server name `intranet`, command `IntranetMcp.exe --stdio` with the full path)
after making a backup of the client's configuration file. Existing entries of other servers SHALL stay unchanged.

#### Scenario: Register in Claude Code
- **WHEN** the user clicks "Register" for Claude Code
- **THEN** the user configuration of Claude Code contains the server `intranet` and a backup of the previous file exists

### Requirement: Moved program folder
If a registered path no longer points to the running `IntranetMcp.exe`, the page and the Overview SHALL show
"Program folder moved – register again".

#### Scenario: Portable zip moved
- **WHEN** the portable folder was moved after registering
- **THEN** the hint is shown and "Register again" fixes the path
