# Intranet MCP Manager

The Manager (`IntranetMcpManager.exe`) runs once per Windows user in the notification area. It owns the browser,
checks every page against your site rules, asks for approvals and writes the log. Every MCP client talks to it through
its own `IntranetMcp.exe`; all clients share the same Manager, the same rules and the same sign-ins.

## Tray icon

| Dot on the icon | Meaning |
|---|---|
| Green | Ready. |
| Yellow | Needs you: an approval is waiting, a sign-in is needed, or access is paused. |
| Red | Cannot work: Microsoft Edge was not found, or the Manager has an error. |

Point at the icon to see the state as text, for example “Intranet MCP – 1 approval waiting”.

## Tray menu

![Tray menu with browser, clients, approvals and new sites](images/tray.png)

A left or right click on the icon opens the menu. The coloured dots show the state at a glance: green = OK,
yellow = needs your attention, red = cannot be used, grey = nothing to show.

| Entry | What it does |
|---|---|
| Title and status line | Dot in the colour of the tray icon and the state in words |
| **Browser** | State of the browser, for example **Idle · starts with the next call** or **Running · invisible · 2 tabs open** |
| **Clients** | How many AI clients are connected right now |
| **Approvals** | How many approvals are waiting for you |
| **New sites** | How many sites were read without a rule; decide about them on the page **Sites** |
| **Open Intranet MCP Manager** | Opens the [main window](#main-window) on **Overview** |
| **Show waiting approvals** | Brings all open approval dialogs to the front |
| **Sign in…** | Opens the browser visibly so you can sign in, for example to SharePoint Online (see [Browser](#browser)) |
| **Pause access** / **Resume access** | Stops every AI access at once, until you resume. Calls fail with “Paused by the user”. |
| **Start with Windows** ✓ | Starts the Manager in the tray when you sign in to Windows (off by default) |
| **Quit** | Stops the Manager and closes the browser. The next client start launches it again. |

## Main window

**Open Intranet MCP Manager** opens the window. Closing the window only hides it: the Manager keeps running in the
tray. Changes apply at once to the next call of every client.

The footer at the bottom left shows the kind of installation (user installation or portable), the version and the
update state (“Updates: up to date”, “Update available (x.y.z)” with **Install update**, “Updates: portable version”);
see [Update](installation.md#update).

### Overview

![Page Overview: state, new sites, calls today, most used sites and recent activity](images/page-overview.png)

| Element | What it shows or does |
|---|---|
| Status line | **Intranet MCP – Ready** or what needs you |
| **Pause access** | Stops every AI access until you click **Resume access** |
| **n new sites – decide** | Sites that were read without a rule. **Open Sites** takes you there. |
| **Browser** | State of the browser |
| **Calls today** | Tool calls of all clients today |
| **Waiting approvals** | Approvals that wait for your answer |
| **Blocked or denied today** | Calls that were blocked by a rule, denied by you or timed out |
| **Clients** | The connected AI clients, and all supported clients with **active**, **set up** or **not set up**. **Connect** opens the page [MCP clients](#mcp-clients). |
| **Most used sites (30 days)** | Sites with the most calls and their current mode |
| **Recent activity** | The last calls with their result; **Open Log** shows all |

### Sites

![Page Sites: default, add rule, test a URL, new sites and the rule table](images/page-sites.png)

Here you decide which sites an AI may read. How rules work is explained in
[Sites and approvals](sites-and-approvals.md).

| Element | What it does |
|---|---|
| **Sites without a rule** | The default for every site without a rule: **Ask** (recommended) or **Blocked** |
| **Add rule** | **Pattern** (for example `wiki.example.local` or `*.example.local/display/HR`), **Mode** and an optional **Label**. Optional: **Search URL** so the AI can search the site, and a **CSS selector** of the main content. **Save rule** stores it. |
| **Test a URL** | Paste an address and click **Test**: shows the mode and the rule that would decide, for example “Blocked – rule wiki.example.local/display/HR”. Nothing is opened. |
| **New sites** | Sites clients asked for that have no rule yet. **Allow**, **Ask** or **Block** creates a rule for the whole site; **Dismiss** hides the entry. |
| **Rules** | All rules with mode, label, whether the site can be searched, calls in 30 days, last call and source: how the rule was made (**manual**, **dialog**, **log**, **new sites** or **import**). Change the mode right in the table; **Edit** and **Delete** per row. **Sign in…** opens the browser visibly at this site, for sites with their own user name and password; not available for `*.` rules and **Blocked**. |
| **Import…** / **Export…** | Load or save the rules as a JSON file, for example to share them with colleagues |

### Log

![Page Log: calls with filters; the selected row can become a rule](images/page-log.png)

One row per tool call: time, client, tool, site and path, result, the rule that **decided** and the mode that would
apply **now**. Page content and search words are never stored; query strings are shown as `?…`.

| Element | What it does |
|---|---|
| Period, client, result filters | Narrow the list: **Today**, **7 days**, **30 days** or all; one client; one result such as **denied** |
| **Search** | Finds rows by site, path or tool |
| **Without rule** | Shows only calls decided by the default |
| **Set rule** | For the selected rows: choose the scope (page, path, site or domain) and the mode, then **Set rule** |
| **Sign in…** | Opens the browser visibly at the address of the selected row, for sites with their own user name and password |
| **Export CSV…** | Saves the filtered rows as a CSV file, for example for Excel |
| **Clear log…** | Deletes all rows after a confirmation |

Results: **ok** (read), **approved** (you allowed it in the dialog), **blocked** (a rule said no), **denied** (you said
no), **timeout** (no answer in time), **paused** (access was paused), **error** (the page could not be read; see
[Troubleshooting](troubleshooting.md)).

### Browser

![Page Browser: state, sign-in, Windows sign-in, sign-in hosts and limits](images/page-browser.png)

Intranet MCP reads pages with the installed Microsoft Edge and a profile of its own, separate from your Edge. The
browser is invisible, starts with the first call and closes after some idle minutes.

| Element | What it does |
|---|---|
| State | **Idle · starts with the next call**, **Running · invisible · n tabs open** or **Microsoft Edge not found**; the Edge version and the profile folder |
| **Close browser now** | Closes the browser; the next call starts it again |
| **Sign-in** | Whether you are signed in. **Sign in…** opens the browser visibly at the **Start page** (optional), for example `https://contoso.sharepoint.com`. Sign in, then click **Done**. |
| **Windows sign-in for** | Leave it empty if your sites work: Edge then sends your Windows sign-in (Kerberos/NTLM) to all sites in the Windows intranet zone. Only for a site outside that zone enter one pattern per line, for example `*.example.local`. **The list replaces the zone:** once it has an entry, only the sites listed here get your Windows sign-in, so include your other intranet sites too. Ask your IT if you are unsure. |
| **Sign-in hosts** | Addresses of sign-in pages such as `login.microsoftonline.com`. They may appear while a page loads, but are never returned to the AI. |
| **Page timeout (5–120 s)** | How long a page may take to load (default 30 s) |
| **Parallel tabs (1–8)** | How many pages load at the same time (default 4) |
| **Close when idle (1–120 min)** | Closes the browser after this many minutes without a call (default 10) |
| **Show browser while working (troubleshooting)** | Shows the browser window while it reads; useful to see why a page fails |
| **Clear sign-ins and cookies…** | Deletes the browser profile after a confirmation. You have to sign in again afterwards. |

### Tools

![Page Tools: Allowed, Ask or Blocked per group and per tool, approval timeout](images/page-tools.png)

What an AI may do at all, independent of the site. The [Tools](tools.md) chapter describes each tool.

| Element | What it does |
|---|---|
| Groups **Read**, **Documents**, **Search**, **Screenshots** | **Allowed**, **Ask** or **Blocked** for the whole group; each tool below can be set differently |
| **System** | Status and the list of sites; always allowed |
| **Approval timeout** | Seconds (10–3600, default 120) the dialog waits for you. No answer denies. |
| **Allowed for this session** | Sites you allowed with **Allow for this session**. **Revoke** ends the exception at once; all end when the Manager quits. |

Blocked tools are not offered to the AI at all. **Ask** opens the approval dialog for every call. If tool and site
disagree, the stricter one wins: a tool on **Ask** asks even on an **Allowed** site.

### MCP clients

For your AI assistant to read intranet pages, it must know the server. This page adds it with one click or provides a
prompt with which the assistant sets itself up.

![Page MCP clients: one card per tool with a toggle between command line and desktop](images/page-clients.png)

The entry is the same for all clients:

| Item | Value |
|---|---|
| Server name | `intranet` |
| Program | `%LOCALAPPDATA%\IntranetMcp\current\IntranetMcp.exe` (written out in the entry). For the portable version, the path in the extracted folder. For OpenCode in WSL, the same path as `/mnt/c/…`. |
| Argument | `--stdio` |

The entry contains no sign-in data and no intranet address. Sign-ins stay in the browser profile of your user account,
never in a client configuration. At the top of the page, **Program** shows the path to the server with **Copy path**.
The path stays the same after updates; for the portable version it changes when you move the folder – then add the
server again.

#### One card per tool

Each card has a toggle at the top right between the command-line and the desktop variant; it starts on the command-line
side. A dot on each half of the toggle shows the status of that side, so you see both without switching.

| Tool | CLI | Desktop |
|---|---|---|
| Claude | Claude Code | Claude Desktop |
| GitHub Copilot | Copilot CLI | VS Code |
| OpenCode | OpenCode | OpenCode Desktop |

A side shows its name, **CLI** or **Desktop**, the status, where the entry is written, the entry itself, the buttons,
the section **Setup prompt** and the test question.

#### Status

| Status | Meaning |
|---|---|
| **set up** | The client has an entry for `IntranetMcp.exe`. For OpenCode with the detected format: **set up · format 1.x** or **set up · format 2.x**. |
| **not set up** | No entry yet |
| **check** (yellow) | OpenCode only: the entry `intranet` is under `mcp` and under `mcp` → `servers`. Keep one; see [Troubleshooting](troubleshooting.md). |
| **File faulty** (red) | The configuration file of the client is not valid JSON. The Manager then writes nothing into it. |
| **copy to set up** | OpenCode in WSL: the Manager cannot see or write the file in WSL; copy the entry or the prompt. |
| **uses OpenCode config** | OpenCode Desktop: green when OpenCode is set up |

If the Copilot CLI is not on the PATH, the Copilot CLI side says “Copilot CLI (“copilot”) not found on PATH – copy the
command or write the file.” Writing the file still works.

#### One-click setup

| Side | Button | What happens |
|---|---|---|
| Claude Code | **Run** | Runs `claude mcp add --scope user intranet -- "<path>\IntranetMcp.exe" --stdio` if the Claude Code CLI is found. Otherwise it shows “Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.” |
| Claude Code | **Copy command** | Copies the same command to the clipboard. Run it in a terminal. |
| Claude Desktop | **Write to config** | Adds the server under `mcpServers` in `%APPDATA%\Claude\claude_desktop_config.json` |
| Copilot CLI | **Write to config** | Adds the server under `mcpServers` in `%USERPROFILE%\.copilot\mcp-config.json` |
| Copilot CLI | **Copy command** | Copies `copilot mcp add intranet -- "<path>\IntranetMcp.exe" --stdio` to the clipboard |
| VS Code | **User mcp.json** | Adds the server under `servers` in `%APPDATA%\Code\User\mcp.json`, so it applies to all workspaces |
| VS Code | **Workspace .vscode/mcp.json …** | Asks for a workspace folder and adds the server to its `.vscode\mcp.json` |
| OpenCode (Windows) | **Write to config** | Adds the server to `%USERPROFILE%\.config\opencode\opencode.jsonc` (or `opencode.json`): directly under `mcp` for OpenCode 1.x, under `mcp` → `servers` for 2.x – the Manager takes the format the file already uses; a new file gets 1.x. Comments in the file are kept. |
| OpenCode (Windows, WSL) | **Copy JSON** | Copies the entry. With **OpenCode runs in: WSL** it uses the `/mnt/c/…` path. |
| OpenCode Desktop | **Copy config path** | OpenCode Desktop has no configuration of its own: it uses the configuration of the OpenCode server it connects to (Windows or WSL). |

When writing to a file:

- The Manager only changes its own entry `intranet`. Other servers and settings stay unchanged and are never moved.
- It first makes a backup next to the file: `<file>.intranet-mcp-backup-<YYYYMMDDhhmmss>`.
- It then reports **Added** with the path of the file and of the backup. If it cannot write, it reports **Not added**
  with the reason.

Then restart the client so it loads the server.

To remove the server from a client, delete the entry `intranet` from its configuration file; for Claude Code run
`claude mcp remove --scope user intranet`.

#### Setup prompt

Each side with an entry has the section **Setup prompt**. The text is folded; **Show prompt** unfolds it, **Hide
prompt** folds it again. **Copy prompt** copies the full text in both states. Paste it into the assistant; the assistant
then sets up the server itself. This helps if you want to follow the entry or if a file was edited by hand.

| Side | Where to paste | What the prompt asks for |
|---|---|---|
| Claude Code | “Paste into Claude Code” | Run the command `claude mcp add …`, remove an existing entry first, check the result with `claude mcp list` |
| Claude Desktop | “for an assistant with file access (e.g. Claude Code)” | Edit `claude_desktop_config.json`, add or replace the entry under `mcpServers`, then restart Claude Desktop |
| Copilot CLI | “Paste into Copilot CLI” | Run `copilot mcp add …`, replace an existing entry in `~/.copilot/mcp-config.json`, check the result with `copilot mcp list` |
| VS Code | “Paste into Copilot Chat in agent mode” | Add or replace the entry under `servers` in the user file `mcp.json`, then open “MCP: List Servers” in VS Code and start `intranet` |
| OpenCode | “Paste into OpenCode” | Run `opencode --version` first, then add or replace the entry directly under `mcp` (1.x) or under `mcp` → `servers` (2.x), move no other servers, then restart OpenCode. With WSL the prompt names `~/.config/opencode/opencode.json` and the `/mnt/c/…` path. |

The prompts for editing a file ask the assistant to back it up first, change nothing else (no tokens, headers or other
servers either) and keep the JSON valid. No prompt contains sign-in data or an intranet address, so you can pass them on
safely.

#### Test question

After restarting the client, check the setup with the test question shown on each side. Replace the address with a page
of your intranet:

> Summarize https://wiki.example.local/display/LAB/Home.

If there is no answer:

- Was the client really restarted? Many clients load their servers only at start.
- Does the side show **set up**? If not, add it again.
- Is an approval waiting? A site without a rule asks first.
- Does the call appear in the **Log**? More causes are in [Troubleshooting](troubleshooting.md).

### Settings

![Page Settings: log retention, query strings, start with Windows, folders](images/page-settings.png)

| Element | What it does |
|---|---|
| **Keep log for (1–365 days)** | Older log rows are deleted (default 30 days) |
| **Keep query strings in the log** | Off (default): the log shows `?…` instead of the part after `?`, which may contain search words or IDs |
| **Start with Windows (in the tray)** | Same as in the tray menu |
| **Folders** | The data folder and the program folder. **Open data folder** and **Open technical log** open them in Explorer. |

Click **Save** after changing the log settings.
