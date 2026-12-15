# Installation

## Requirements

- Windows 10 or Windows 11, x64, a normal user account. No administrator rights are needed: everything is installed
  into your user profile.
- **Microsoft Edge**, which comes with Windows. Intranet MCP uses it with a profile of its own; your own Edge, its
  tabs, favourites and passwords stay untouched.
- No .NET installation needed: the program brings its own runtime.
- An MCP client: Claude Code, Claude Desktop, GitHub Copilot CLI, VS Code with GitHub Copilot, or OpenCode (1.x and 2.x,
  also in WSL).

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
3. Add Intranet MCP to your MCP client (next section).

## Use the portable zip

1. Extract the zip into a folder of your choice, for example `C:\Tools\IntranetMcp`.
2. Start `IntranetMcpManager.exe` once.
3. Add Intranet MCP to your MCP client. The Manager uses the path of that folder.

If you move the folder later, add the server to your clients again (page **MCP clients**) and switch
**Start with Windows** off and on, so both point to the new folder.

## Add to MCP clients

![Page MCP clients: one card each for Claude, GitHub Copilot and OpenCode](images/page-clients.png)

1. Open the Manager: click the tray icon, then **Open Intranet MCP Manager**.
2. Go to the page **MCP clients** and find the card of your tool. Pick the command-line or the desktop variant at the top
   right of the card.
3. Click **Run** (Claude Code), **Write to config** (Claude Desktop, Copilot CLI, OpenCode) or **User mcp.json** (VS
   Code). Or click **Copy prompt** and paste the prompt into the assistant; it then sets up the server itself.
   When the Manager writes a file, it makes a backup first and only changes its own entry `intranet`.
4. Restart the client. In Claude Code, `/mcp` lists **intranet** with its tools.

For OpenCode in WSL choose **OpenCode runs in: WSL** and copy the entry or the prompt; the Manager cannot write into WSL.
For Claude Code on the command line:

```
claude mcp add --scope user intranet -- "%LOCALAPPDATA%\IntranetMcp\current\IntranetMcp.exe" --stdio
```

All buttons and states are described in [MCP clients](manager.md#mcp-clients).

The client always starts `IntranetMcp.exe`. It starts the Manager by itself if the Manager is not running.

## Update

- **Setup:** the installed Manager keeps itself up to date. At start and every six hours while it runs it checks the
  GitHub releases; the footer shows the result. **Install update** asks first; after **Yes** Edge and running server
  instances are closed, the update is installed and the Manager restarts in the tray. Your AI clients start the server
  again on their next call. A prerelease installation (for example 0.3.0-rc.1) also gets newer prereleases, a regular
  one only regular releases. Running a newer setup by hand works too.
- **Portable zip:** quit the Manager (tray menu **Quit**), replace the folder content with the new zip.

Rules, log and browser sign-ins are kept in `%LOCALAPPDATA%\IntranetMcpData\` and survive every update.

## Uninstall

- **Setup:** Windows **Settings → Apps → Installed apps → Intranet MCP Manager → Uninstall**. This removes the program
  and its autostart entry.
- **Portable zip:** switch **Start with Windows** off, quit the Manager, delete the folder.

Your data folder `%LOCALAPPDATA%\IntranetMcpData\` stays in both cases. Delete it as well if you want to remove rules,
log and sign-ins. Also remove the entry `intranet` from your clients: delete it from the
client's configuration file, or run `claude mcp remove --scope user intranet` for Claude Code.
