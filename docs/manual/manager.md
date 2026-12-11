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

The footer at the bottom left shows the kind of installation (user installation or portable) and the version.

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
| **Active clients** | Names of the connected AI clients |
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
| **Rules** | All rules with mode, label, whether the site can be searched, calls in 30 days, last call and source: how the rule was made (**manual**, **dialog**, **log**, **new sites** or **import**). Change the mode right in the table; **Edit** and **Delete** per row. |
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
| **Windows sign-in for** | Sites outside the Windows intranet zone that should get your Windows sign-in (Kerberos/NTLM), one pattern per line, for example `*.example.local`. Ask your IT if you are unsure. |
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

![Page MCP clients: register, remove, copy configuration or setup prompt](images/page-clients.png)

| Element | What it does |
|---|---|
| State | **Registered** or **Not registered**, and the configuration file of the client |
| **Register** / **Register again** | Writes the entry `intranet` into the client's configuration. A backup is made first; other entries stay. |
| **Remove** | Takes the entry `intranet` out again |
| **Copy configuration** | Copies the entry, to paste it into the configuration by hand |
| **Copy setup prompt** | Copies a prompt that asks the AI in that client to set itself up |
| **Try it** | Example questions to start with |

Restart the client after registering.

### Settings

![Page Settings: log retention, query strings, start with Windows, folders](images/page-settings.png)

| Element | What it does |
|---|---|
| **Keep log for (1–365 days)** | Older log rows are deleted (default 30 days) |
| **Keep query strings in the log** | Off (default): the log shows `?…` instead of the part after `?`, which may contain search words or IDs |
| **Start with Windows (in the tray)** | Same as in the tray menu |
| **Folders** | The data folder and the program folder. **Open data folder** and **Open technical log** open them in Explorer. |

Click **Save** after changing the log settings.
