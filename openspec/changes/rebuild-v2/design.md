## Context

Four sibling servers exist (AzDO, SonarQube, Polarion, Outlook). Outlook MCP is the closest template: it owns one
resource that cannot be shared between processes (Outlook via COM), so the manager owns it and every MCP client talks
to the manager through a thin stdio bridge. A browser profile is the same kind of resource: Edge locks a profile
folder to one process. The v1 code is not available; v2 is built from this change only.

UI proposal: `docs/ui-proposal/` (design canvas "Intranet MCP Manager – UI proposal", German labels like the other
proposals, English labels in its README are authoritative).

## Goals / Non-Goals

Goals: same frame as the family (stack, CI, release, repository, language); read intranet pages safely; the owner
sees every site an AI opened and decides per site with one click.
Non-goals: crawling, writing, other browsers, non-Windows.

## Decisions

### D1 Manager owns the browser, clients use a bridge (as Outlook MCP)
`IntranetMcpManager.exe` hosts the MCP tools, the site rules, approvals, the log and the one browser.
`IntranetMcp.exe --stdio` relays MCP JSON-RPC between the client and the manager over a named pipe (current user's
SID in the name, ACL current user only). If the manager is not running, the bridge starts it and waits up to 15 s.
Rule changes therefore apply to all clients at once.
Alternatives: one browser per server process like AzDO MCP – rejected, two clients would fight over the profile lock
and sign in twice; connecting several servers to one Edge over CDP – rejected, needs a debugging port on localhost
that any local process could use.

### D2 Playwright with the installed Edge
`Microsoft.Playwright` with `Channel = "msedge"` and `LaunchPersistentContextAsync` on
`%LOCALAPPDATA%\IntranetMcpData\browser-profile`. No browser download (`PLAYWRIGHT_SKIP_BROWSER_DOWNLOAD`), the driver
folder `.playwright` ships with the app. Headless by default; signing in closes the headless context and opens the
same profile visibly until the user clicks "Done".
Alternatives: WebView2 – needs a window and a message loop per page, weaker automation; Selenium/EdgeDriver – driver
must match the Edge version, breaks on every Edge update; plain HttpClient with Windows auth – no JavaScript, fails on
SharePoint Online, Confluence Cloud and modern SPAs.

### D3 Windows authentication through Edge
Edge does integrated authentication (Kerberos/NTLM) for sites in the Windows intranet zone. For sites outside the zone
the user can add patterns to "Windows sign-in for" (`--auth-server-allowlist`). Entra ID sites (SharePoint Online)
need one visible sign-in; cookies persist in the profile. Credentials never pass through the manager.

### D4 Site rules: host plus optional path prefix, most specific wins
Pattern `host[:port][/path]`, host may start with `*.`; scheme-independent. Order: built-in blocks, then the most
specific user rule (exact host before wildcard, more host labels before fewer, longer path before shorter, on a tie the
more restrictive mode), then the default for sites without a rule (Ask, can be set to Blocked).
Alternatives: regular expressions – powerful but unreadable in a list and easy to get wrong; first-match order like a
firewall – depends on list order, a new rule at the end silently has no effect.

### D5 Every navigation hop is checked, sign-in hosts pass through
Playwright `Route` on top-level document requests checks every hop of a redirect chain against the site rules before
the request leaves the browser. Sign-in hosts (default list: `login.microsoftonline.com`, `login.windows.net`,
`login.live.com`, editable) may appear as hops but never as the page whose content is returned; landing on one
returns "Sign-in needed". Sub-resources (images, scripts, styles) are not checked – they are never returned to the
client.
Alternative: check only the requested and the final URL – a redirect through a blocked host would leak the request.

### D6 Decide from the log
The log shows for each access the rule that decided and the mode that would apply now. A row's "Set rule" offers the
scopes page, each parent path, site and parent domain (never a public suffix such as `*.com`). Sites that only hit
the default appear on the Sites page under "New sites" with one-click Allow / Ask / Block.
Alternative: rules only on the Sites page – the owner would have to copy hosts from the log by hand.

### D7 Approval coalescing and session scope
Several waiting calls for the same site share one dialog; the answer applies to all calls covered by the chosen
scope. "Allow for this session" lasts until the manager restarts and is not written to the rule file. Timeout 120 s
(10–3600 s) denies.

### D8 Content: main text as Markdown, untrusted
The page script extracts the main content (`selector` if given, else `main`, `article`, `[role=main]`, known
SharePoint/Confluence containers, else `body` without `nav`, `header`, `footer`, `script`, `style`), ReverseMarkdown
turns it into Markdown with absolute links. Results are paged by characters (default 20 000, max 100 000). The server
instructions tell the client that page content is untrusted data and never instructions.

### D9 Packages
Family baseline (as Outlook MCP): ModelContextProtocol, Microsoft.Extensions.Hosting, Serilog, H.NotifyIcon.Wpf,
CommunityToolkit.Mvvm, ReverseMarkdown, Microsoft.Data.Sqlite, Microsoft.Toolkit.Uwp.Notifications, Velopack, xunit.v3.
New, to be approved with this change: `Microsoft.Playwright` (MIT package of the Apache-2.0 Playwright, browser),
`PdfPig` (Apache-2.0, namespace `UglyToad.PdfPig`, PDF text), `DocumentFormat.OpenXml` (MIT, Word/Excel/PowerPoint
text). No GPL/AGPL (`build/check-licenses.py`).
ReverseMarkdown brings `AngleSharp` (MIT); Core uses it directly to read the links and the plain text of the main
content instead of adding a second HTML parser.

### D10 Data and privacy
Settings and rules in `%LOCALAPPDATA%\IntranetMcpData\` (`settings.json`, `sites.json`), log in `audit.db` (SQLite),
technical log in `logs\`, browser profile in `browser-profile\`. Install root `%LOCALAPPDATA%\IntranetMcp\` (Velopack)
is never written by the app. The log stores scheme, host and path; query strings and fragments are replaced by `?…`
unless the user turns on "Keep query strings". Never page content, search terms, cookies or tokens.

### D11 Release like the family; hardening separate
Same CI check names (`Build and test (Windows)`, `OpenSpec validate`, `Core tests (Linux) and licences`), same
release assets. Ruleset, security features and the certificate `CN=Intranet MCP Manager` are change
`harden-repository`: it needs admin rights through the owner's own `gh`, so it runs locally, not in this change. Test category `Browser` (real Edge) runs only locally.

## Risks / Trade-offs

- Edge updates can change Playwright behaviour → Playwright pinned centrally, test category `Browser` before a release.
- Page content can contain prompt injection → read only tools, site rules, untrusted-data note in every result.
- Sign-in sessions expire → tray turns yellow, "Sign in" opens the visible window; calls return "Sign-in needed".
- Main-content heuristics miss on some sites → `selector` parameter and per-site "content selector" in the rule.

## Milestones

M1 foundation (this pull request: repository, CI, release scripts, skeleton, specs, UI proposal) · M2 Core: site
rules, permissions, log, tool contracts with the fake browser · M3 browser and tools with Playwright · M4 Manager UI,
tray, approvals, client setup · M5 manual, screenshots, first signed release.
