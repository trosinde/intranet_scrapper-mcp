# Installation

## Requirements

- Windows 10 or 11, x64, a normal user account – no administrator rights
- Microsoft Edge (installed with Windows). Intranet MCP uses it with its own profile; your own Edge stays untouched.

## Setup or portable zip

| Variant | File | Updates |
|---|---|---|
| Setup (recommended) | `IntranetMcp-win-Setup.exe` | yes, from the GitHub releases |
| Portable | `IntranetMcp-<version>-portable.zip` | no – download new versions yourself |

The setup installs into `%LOCALAPPDATA%\IntranetMcp\`. Your rules, log and browser sign-ins are kept in
`%LOCALAPPDATA%\IntranetMcpData\` and survive an update or uninstall.

## Register in an MCP client

Open **MCP clients** in the manager and click **Register** next to Claude Code, Claude Desktop, OpenCode or VS Code.
The manager makes a backup of the client's configuration first.

## Uninstall

Windows Settings › Apps › Intranet MCP Manager › Uninstall. Delete `%LOCALAPPDATA%\IntranetMcpData\` as well if you
want to remove rules, log and sign-ins.
