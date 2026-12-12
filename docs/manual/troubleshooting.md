# Troubleshooting

When a tool fails, the AI gets an error code and an English message. Most AI clients show the message; ask the AI for
the exact text if it only says that something failed. The page **Log** shows the result of every call.

## Error codes

### BLOCKED

| Message | Cause | Fix |
|---|---|---|
| Blocked: rule wiki.example.local/display/HR | A site rule is **Blocked** | Change the rule on the page **Sites** if the AI should read the site |
| Blocked: no rule for docs.example.local | No rule, and the default is **Blocked** | Add a rule, or allow the site under **New sites** |
| Blocked: redirect to other.example.local | The page forwarded to a site that is blocked | Check the rule of the target site |
| Blocked: loopback address, link-local address, only http and https, user name or password in the URL | Built-in protection | Cannot be allowed |
| Tool blocked: intranet_screenshot is blocked in Intranet MCP Manager | The tool is **Blocked** on the page **Tools** | Change it on the page **Tools** |

### DENIED_BY_USER

“Denied by the user. Nothing was opened.” – You clicked **Deny** or **Always block** in the approval dialog or the
notification. Nothing to fix; allow it next time if you want.

### TIMEOUT_APPROVAL

“No answer – denied. Nothing was opened.” – Nobody answered the approval dialog in time (default 120 s). Ask again
and answer the dialog, or raise the **Approval timeout** on the page **Tools**. **Show waiting approvals** in the tray
menu brings hidden dialogs to the front.

### PAUSED

“Paused by the user. Resume access in Intranet MCP Manager.” – Access is paused. Click **Resume access** in the tray
menu or on the Overview.

### SIGN_IN_NEEDED

| Message | Fix |
|---|---|
| Sign-in needed for contoso.sharepoint.com – open Intranet MCP Manager and sign in | Tray menu **Sign in…**, sign in in the Edge window, then **Done** in the Manager. Ask the AI again. |
| Sign-in is in progress. Finish it in the browser window and click Done in Intranet MCP Manager. | Finish the sign-in and click **Done** |
| wiki.example.local asks for your Windows sign-in, but Edge does not send it to this site. Check "Windows sign-in for" on the page Browser of Intranet MCP Manager. | See below; **Sign in…** does not help here |

Edge sends your Windows sign-in only to certain sites. On the page **Browser**, look at **Windows sign-in for**:

- **The list is empty:** the site is not in the Windows intranet zone. Ask your IT to add it there, or enter it in the
  list together with your other intranet sites, for example `*.example.local`.
- **The list has entries:** only these sites get your Windows sign-in. Add the missing site, or empty the list if your
  sites are in the Windows intranet zone.

Click **Save**, then **Close browser now**, and ask the AI again.

### NAVIGATION_FAILED

| Message | Cause | Fix |
|---|---|---|
| HTTP 404 Not Found for wiki.example.local/display/LAB/Gone | The page does not exist (404), you have no access (403) or the server has a problem (5xx) | Check the address in your own browser |
| Could not open wiki.example.local: … | Name not found, no network, VPN not connected, certificate error | Check the network and VPN; open the address in your own Edge |
| Too many redirects for wiki.example.local | The site forwards in a loop, often a sign-in problem | **Sign in…**, or **Clear sign-ins and cookies…** and sign in again |
| Could not download from contoso.sharepoint.com. | A document could not be downloaded | Check the address and your access |
| The browser closed during the call. | The browser was closed or crashed | Ask again |

### PAGE_TIMEOUT

“wiki.example.local did not finish loading within 30 s.” – The page is slow. Raise **Page timeout** on the page
**Browser** (up to 120 s). Switch on **Show browser while working** to watch what the page does.

### BROWSER_UNAVAILABLE

| Message | Fix |
|---|---|
| Microsoft Edge not found. Open Intranet MCP Manager, page Browser. | Install Microsoft Edge, or ask your IT. The tray icon is red. |
| The browser is being reset. Try again. | Wait a moment and ask again |

### UNSUPPORTED_CONTENT

| Message | Fix |
|---|---|
| … is a file (application/pdf), not a page. Use intranet_read_document. | The AI used the wrong tool; it usually retries by itself |
| Unsupported file type: application/zip | Only PDF, Word, Excel and PowerPoint can be read |
| The file is larger than 50 MB. | Too large; open it yourself |
| The PDF is password protected. / The … file is damaged or encrypted. | Cannot be read |

### INVALID_ARGUMENT

The AI called a tool with a wrong value, for example an address that is not `http` or `https`, an unknown site for
`intranet_search` (“No search URL for … – add one on the Sites page”) or a CSS selector that matches nothing
(“Selector '…' not found on the page”). The AI usually corrects itself. For the search, add a **Search URL** to the
site's rule on the page **Sites**.

## MCP clients

### Not added – the file was not changed

**Cause:** the configuration file of the client is faulty; the side shows **File faulty**. The Manager deliberately does
not change a faulty file.

**Fix:** correct the file in an editor, or use **Copy prompt** and let the assistant do the setup
([MCP clients](manager.md#mcp-clients)). If only a Windows message is shown, the file is read-only or open in the client
– quit the client and try again.

### OpenCode: entry on both levels

> ““intranet” is under “mcp” and under “mcp” → “servers” – keep one”

**Cause:** `opencode.json` has the entry `intranet` twice: directly under `mcp` (OpenCode 1.x) and under `mcp` →
`servers` (OpenCode 2.x). The OpenCode side shows **check**.

**Fix:** keep the level of your OpenCode version (`opencode --version`) and delete the other entry, or click **Copy
prompt** and paste it into OpenCode.

### Copilot CLI not found

> “Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.”

**Cause:** the command `copilot` is not on the search path (`PATH`).

**Fix:** **Write to config** writes the entry without the CLI; or click **Copy command** and run it in a terminal where
`copilot` works.

### Claude Code not found

> “Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.”

**Cause:** the command `claude` is not on the search path (`PATH`), so **Run** cannot call it.

**Fix:** click **Copy command** and run it in a terminal where `claude` works.

## Other problems

| Problem | Fix |
|---|---|
| The AI client does not list the Intranet MCP tools | Page **MCP clients**: does the side show **set up**? If not, add the server again; then restart the client. In Claude Code: `/mcp`. After moving the portable folder, add the server again even if the side shows **set up**. |
| No tray icon | Start **Intranet MCP Manager** from the Start menu. Check the hidden icons behind **^** next to the clock. |
| The AI gets nothing and no dialog appears | Tray menu **Show waiting approvals**; check whether access is paused |
| SmartScreen warns when starting the setup | **More info → Run anyway**; see [Installation](installation.md) |
| Clients lost the connection after **Quit** or a restart of the Manager | Restart the client, or in Claude Code `/mcp` and reconnect |

If nothing helps, open the technical log (page **Settings**, **Open technical log**) and send it with a description to
your support. It contains no page content.
