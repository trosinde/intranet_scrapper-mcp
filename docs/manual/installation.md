# Installation

## Requirements

- Windows 10 or Windows 11, x64, a normal user account. No administrator rights are needed: everything is installed
  into your user profile.
- **Microsoft Edge**, which comes with Windows. Intranet MCP uses it with a profile of its own; your own Edge, its
  tabs, favourites and passwords stay untouched.
- No .NET installation needed: the program brings its own runtime.
- An MCP client, for example Claude Code, Claude Desktop, OpenCode or VS Code with GitHub Copilot.

## Download

Every release on [GitHub Releases](https://github.com/trosinde/intranet_scrapper-mcp/releases) has these files:

| File | Use |
|---|---|
| `IntranetMcp-win-Setup.exe` | Setup per user (recommended). Installs into `%LOCALAPPDATA%\IntranetMcp`, creates a Start menu entry. |
| `IntranetMcp-<version>-portable.zip` | The same program as a folder. Extract anywhere and start `IntranetMcpManager.exe`. |
| `IntranetMcp-Manual-<version>.pdf` | This manual. |
| `SHA256SUMS.txt` | Checksums of all files. |

Releases are signed with the certificate `CN=Intranet MCP Manager` (see `SECURITY.md` in the repository for its
thumbprint). It is a self-signed certificate, so Windows SmartScreen may warn on the first start: choose
**More info → Run anyway**. If a company policy blocks the setup, use the portable zip.

Check a download (PowerShell):

```powershell
Get-FileHash .\IntranetMcp-win-Setup.exe -Algorithm SHA256
Get-AuthenticodeSignature .\IntranetMcp-win-Setup.exe
```

The hash must match the line in `SHA256SUMS.txt`.

## Install with the setup

1. Start `IntranetMcp-win-Setup.exe`. It installs without asking for administrator rights and starts the Manager.
2. The tray icon appears in the notification area at the bottom right of the screen. If you do not see it, click
   the small arrow **^** next to the clock.
3. Register Intranet MCP in your MCP client (next section).

## Use the portable zip

1. Extract the zip into a folder of your choice, for example `C:\Tools\IntranetMcp`.
2. Start `IntranetMcpManager.exe` once.
3. Register Intranet MCP in your MCP client. The Manager uses the path of that folder.

If you move the folder later, register the clients again (page **MCP clients**, **Register again**) and switch
**Start with Windows** off and on, so both point to the new folder.

## Register in MCP clients

![Page MCP clients: Claude Code and VS Code registered, Claude Desktop and OpenCode not yet](images/page-clients.png)

The easy way:

1. Open the Manager: click the tray icon, then **Open Intranet MCP Manager**.
2. Go to the page **MCP clients**.
3. Click **Register** next to your client. The Manager makes a backup of the client's configuration file first and
   only adds its own entry `intranet`; other entries stay as they are.
4. Restart the client. In Claude Code, `/mcp` lists **intranet** with its tools.

The manual way, for clients the Manager does not know or for OpenCode in WSL: click **Copy configuration** and paste
the entry into the client's configuration, or **Copy setup prompt** and give the prompt to the AI in that client. For
Claude Code on the command line:

```
claude mcp add --scope user intranet -- "%LOCALAPPDATA%\IntranetMcp\current\IntranetMcp.exe" --stdio
```

The client always starts `IntranetMcp.exe`. It starts the Manager by itself if the Manager is not running.

## Update

- **Setup:** download and run the setup of the new version; it updates in place.
- **Portable zip:** quit the Manager (tray menu **Quit**), replace the folder content with the new zip.

Rules, log and browser sign-ins are kept in `%LOCALAPPDATA%\IntranetMcpData\` and survive every update.

## Uninstall

- **Setup:** Windows **Settings → Apps → Installed apps → Intranet MCP Manager → Uninstall**. This removes the program
  and its autostart entry.
- **Portable zip:** switch **Start with Windows** off, quit the Manager, delete the folder.

Your data folder `%LOCALAPPDATA%\IntranetMcpData\` stays in both cases. Delete it as well if you want to remove rules,
log and sign-ins. Remove the entry `intranet` from your clients first: page **MCP clients**, **Remove**.
