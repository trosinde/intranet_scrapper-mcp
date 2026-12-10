## Why

The intranet scraper v1 lets AI clients read intranet pages through Edge with the Windows sign-in, but it was built
before the owner's other MCP servers and follows none of their rules: no spec, no tests in CI, no signed release, no
manual, no protected repository, and no control over *which* sites an AI may read. The owner wants v2 as a clean
re-implementation in the same style as AzDO MCP, SonarQube MCP, Polarion MCP and Outlook MCP, and one new feature that
matters most for an intranet: every site an AI client opens shows up in the log, and from there – or from a list –
the owner decides per site **Allow**, **Ask** or **Block**.

## What Changes

- New product **Intranet MCP Manager**: `IntranetMcpManager.exe` (WPF tray, MCP server, the one browser) and
  `IntranetMcp.exe` (stdio bridge for MCP clients), same architecture as Outlook MCP.
- **Browser** (`browser-session`): installed Microsoft Edge via Playwright, own persistent profile, invisible by
  default, a visible window only for signing in; Windows authentication through Edge.
- **Read-only tools** (`intranet-tools`): read a page as Markdown, list links, read documents (PDF, Office), search a
  site, take a screenshot, list the site rules. Nothing is clicked, typed or submitted.
- **Site access** (`site-access`): rules `host[/path]` with mode Allowed / Ask / Blocked, most specific rule wins,
  default for unknown sites, built-in blocks (loopback, metadata address, `file:`), redirects and sign-in pages
  checked hop by hop.
- **Approvals** (`approval-flow`): dialog and toast for Ask, with "Allow once", "Deny" and "Remember" for page, path,
  site or domain; timeout denies.
- **Tool permissions** (`tool-permissions`): Allowed / Ask / Blocked per tool group and tool, combined with the site
  mode (most restrictive wins).
- **Log** (`audit-log`): every page access with client, tool, site, path, result and the rule that decided; decide a
  rule directly from a log row; list of new sites without a rule.
- **Manager UI** (`manager-ui`, `tray`, `client-setup`): pages Overview, Sites, Log, Browser, Tools, MCP clients,
  Settings; tray with coloured status; registration in Claude Code, Claude Desktop, OpenCode, VS Code.
- **Family frame** (`packaging`, `repository-setup`): CI checks, signed release with Velopack setup, portable zip,
  manual PDF, `SHA256SUMS.txt`; repository ruleset and own certificate `CN=Intranet MCP Manager` by script.

## Capabilities

### New Capabilities
- `architecture`: processes, pipe, data folders, single instance.
- `browser-session`: Edge, profile, sign-in, Windows authentication, limits.
- `intranet-tools`: the tool catalogue and result format.
- `site-access`: site rules and how a URL is decided.
- `approval-flow`: Ask dialog, toast, remember, timeout.
- `tool-permissions`: modes per tool group and tool.
- `audit-log`: what is logged, retention, decisions from the log.
- `manager-ui`: the main window pages.
- `tray`: tray icon, colours and menu.
- `client-setup`: registration in MCP clients.
- `packaging`: CI, release, manual, signing.
- `repository-setup`: desired GitHub repository state, applied and audited by script.

### Modified Capabilities
- none (empty repository)

## Impact

- New repository content: `src/`, `tests/`, `build/`, `docs/`, `.github/`, `openspec/`.
- New packages beyond the family baseline: `Microsoft.Playwright`, `UglyToad.PdfPig`, `DocumentFormat.OpenXml`
  (design D9) – to be approved by the owner with this change.
- GitHub: the owner runs `build/Setup-Repository.ps1` once after the foundation pull request is merged.

## Out of scope

- Writing to sites (forms, comments, uploads, clicks) – v2 is read only.
- Crawling a whole site or following links automatically; every page is one explicit tool call.
- Sites outside the user's own browser session (other users, service accounts).
- Firefox, Chrome, WebView2; Linux and macOS.
- Migration of v1 settings (v1 code and settings are not available; the rules start empty).
- Caching of page content between calls.
