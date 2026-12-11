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

A site on your company network asks for a sign-in although you are signed in to Windows: add it to **Windows sign-in
for** on the page **Browser**, for example `*.example.local`.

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

## Other problems

| Problem | Fix |
|---|---|
| The AI client does not list the Intranet MCP tools | Page **MCP clients**: is the client **Registered**? Click **Register again** and restart the client. In Claude Code: `/mcp`. |
| No tray icon | Start **Intranet MCP Manager** from the Start menu. Check the hidden icons behind **^** next to the clock. |
| The AI gets nothing and no dialog appears | Tray menu **Show waiting approvals**; check whether access is paused |
| SmartScreen warns when starting the setup | **More info → Run anyway**; see [Installation](installation.md) |
| Clients lost the connection after **Quit** or a restart of the Manager | Restart the client, or in Claude Code `/mcp` and reconnect |

If nothing helps, open the technical log (page **Settings**, **Open technical log**) and send it with a description to
your support. It contains no page content.
