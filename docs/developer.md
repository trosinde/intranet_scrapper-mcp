# Development

## Requirements

| Tool | Version / note |
|---|---|
| Windows | x64. The WPF app, the setup, signing and the `Browser` tests need Windows. |
| .NET SDK | as in [`global.json`](../global.json) |
| PowerShell | 7 (`pwsh`) for the scripts in `build/` |
| Velopack CLI `vpk` | local tool from [`dotnet-tools.json`](../dotnet-tools.json): `dotnet tool restore` |
| Microsoft Edge | manual PDF and the `Browser` tests |
| Node.js | 22, only for `openspec validate` |

## Build and test

```powershell
dotnet build IntranetMcp.slnx -c Release
dotnet test --solution IntranetMcp.slnx -c Release --filter-not-trait "Category=Browser"
npx @fission-ai/openspec@1.17.0 validate --all --strict
pwsh ./build/Build-Manual.ps1 -SkipPdf
```

Set `INTRANETMCP_DATA` to a temporary folder for manual runs so the real profile in
`%LOCALAPPDATA%\IntranetMcpData\` stays untouched.

## Architecture

```text
MCP client ──stdio──► IntranetMcp.exe ──named pipe (user only)──► IntranetMcpManager.exe
                                                                    ├─ MCP tools (Core)
                                                                    ├─ site rules, permissions, approvals, log (Core)
                                                                    └─ IBrowser → Playwright → installed Edge (Browser)
```

Core (`src/IntranetMcp.Core`, no Windows or Playwright dependency):

| Folder | What |
|---|---|
| `Sites/` | `SitePattern`, `SiteRuleSet.Decide` (built-in blocks, most specific rule, default), `RuleScopes`, `SiteRuleStore` (`sites.json`) |
| `Access/` | `AccessController` (pause, tool mode × site mode), `ApprovalBroker` (one prompt per site, scopes, timeout), `NavigationGuard` (every hop) |
| `Audit/` | `SqliteAuditLog` (`audit.db`): records, filters, retention, new sites, CSV; `UrlRedaction` |
| `Browsing/` | `IBrowser` contract; implementations in `IntranetMcp.Browser` (Playwright) and `IntranetMcp.Fake` (tests) |
| `Content/` | Markdown/text/links of the main content, paging, document detection |
| `Bridge/` | `ManagerConnector` (start on demand, 15 s), `StreamRelay`, `UnavailableResponder` |
| `Clients/` | `ClientSetupService` (detect, write with backup, prompts), `ClientsPage` with `ToolCard` and `ClientCard` (page **MCP clients** without WPF, same as in AzDO MCP), `JsoncEditor` |
| `Autostart/` | `AutostartManager` (HKCU Run value) |
| `Tools/` | the seven tools, `ToolGate` (one log record per call), `ToolCatalog` (blocked tools not listed) |
| `Hosting/` | `McpSession`, `ToolRegistry` |

A tool call: `ToolGate` (pause, blocked tool) → tool → `IBrowser` asks the call's `NavigationGuard` before each hop →
`AccessController` (built-in blocks, rule, tool mode, session, `ApprovalBroker`) → content → one `AuditRecord`.
The contract tests in `tests/IntranetMcp.Tests/BrowserContract.cs` run against the fake; the Playwright browser runs
the same tests in the category `Browser`.

## Browser (`src/IntranetMcp.Browser`)

| File | What |
|---|---|
| `PlaywrightBrowser.cs` | `IBrowser` with Edge: lifecycle (start on first call, idle close, sign-in window, clear profile), tab limit, page timeout, errors |
| `NavigationTab.cs` | per call: DevTools `Fetch` interception of main-frame documents; asks the guard for every hop, redirects included; reads downloads into memory |
| `ContentScript.cs` | the only script run in pages: main content by selector or landmarks |
| `DocumentTextExtractor.cs` | PDF (PdfPig), DOCX, XLSX, PPTX (OpenXml) text, cut at 5 million characters |

Playwright routes are not used for the hop check: they do not see the requests of HTTP redirects. The `Fetch` domain
pauses each of them, so a redirect to a blocked host is refused before it leaves the browser. Time spent waiting for
an approval does not count towards the page timeout.

Browser tests (category `Browser`) start a local HTTP server and a browser with a throwaway profile. Without Edge
(Linux) they run against Google Chrome:

```
INTRANETMCP_TEST_BROWSER_CHANNEL=chrome dotnet test --project tests/IntranetMcp.Tests --filter-trait "Category=Browser"
```

Decisions and alternatives: [`openspec/changes/archive/2026-12-11-rebuild-v2/design.md`](../openspec/changes/archive/2026-12-11-rebuild-v2/design.md).

## Manager (`src/IntranetMcp.Manager`)

| Folder | What |
|---|---|
| `Hosting/` | `ManagerHost` (composition root), `PipeServer` (pipe with the user's SID, ACL user only, network denied), `ToolPublisher`, `Maintenance` (log retention), `ManagerLogging` |
| `Shell/` | main window, navigation, `StatusService` (tray and Overview facts), `SignInFlow` (visible sign-in window with Done), `Ui` (registration) |
| `Pages/` | Overview, Sites, Log, Browser, Tools, MCP clients, Settings |
| `Approvals/` | `ApprovalPresenter` (one dialog per waiting site, kept in line with `ApprovalBroker`), `ApprovalWindow`, `ToastNotifier` |
| `Tray/` | tray icon with status dot, menu window |

A second start of the manager signals the first through a named event (`…show`) and exits; the first shows its
window. Started with `--from-bridge` or `--autostart` the manager stays in the tray.

`tools/Screenshots` (not in the solution, Windows only) renders the real views with placeholder data into
`docs/manual/images/`; the workflow `screenshots.yml` runs it on pull requests that touch the manager and uploads the
images as artifact. Commit them from the artifact when the UI changed.

## Release

```powershell
./build/Build-Release.ps1 -Version 2.0.0-rc.1                                     # unsigned prerelease
./build/Build-Release.ps1 -Version 2.0.0 -CertificateThumbprint <thumbprint>      # signed
```

Result in `artifacts/release`: `IntranetMcp-win-Setup.exe`, `IntranetMcp-<v>-portable.zip`,
`IntranetMcp-<v>-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json`, `IntranetMcp-Manual-<v>.pdf`,
`SHA256SUMS.txt`.

## Workflows

| Workflow | Trigger | Result |
|---|---|---|
| [CI](../.github/workflows/ci.yml) | push to `main`, pull request, manual | `Build and test (Windows)`, `OpenSpec validate` (both required), `Core tests (Linux) and licences` |
| [Release](../.github/workflows/release.yml) | tag `v*.*.*`, manual | signed build, GitHub release with all assets |
| [Screenshots](../.github/workflows/screenshots.yml) | PR changing the manager or the tool, manual | artifact `screenshots` with `docs/manual/images/*.png` |
| [Signing test](../.github/workflows/signing-test.yml) | PR changing the release scripts, manual | signed build with a throwaway certificate, tamper check |

## Repository setup

Once, by the owner, in a local Claude Code session with his `gh` login: `/setup-repository`, or
`pwsh build/Setup-Repository.ps1 -WhatIf`, then without `-WhatIf`. It sets the repository settings, security
features, Actions settings, the ruleset "main protection" and creates the certificate `CN=Intranet MCP Manager` with
the secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD`. Audit: `pwsh build/Test-RepositorySetup.ps1`.

## Way of working

Spec-driven with OpenSpec: change → owner approval → tests first → implementation → PR → archive. See
[`CLAUDE.md`](../CLAUDE.md).
