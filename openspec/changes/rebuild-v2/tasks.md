## 1. M1 Foundation (pull request `rebuild-v2-foundation`)

- [x] 1.1 Repository files: `LICENSE` (MIT), `SECURITY.md`, `CONTRIBUTING.md`, PR template, grouped Dependabot,
      `.editorconfig`, `global.json`, `dotnet-tools.json` (vpk), `Directory.Build.props`, `Directory.Packages.props`
- [x] 1.2 Workflows `ci.yml`, `release.yml`, `signing-test.yml` with the family check names
- [x] 1.3 `build/`: `Build-Release.ps1`, `Test-ReleaseSignatures.ps1`, `Build-Manual.ps1` + `ManualBuilder`,
      `Setup-Repository.ps1`, `RepositoryState.ps1`, `Test-RepositorySetup.ps1`, `coverage-gate.ps1`, `check-licenses.py`
- [x] 1.4 Solution skeleton `IntranetMcp.slnx` (Core, Browser, Manager, Stdio, tests) that builds and tests in CI; Fake follows in M2
- [x] 1.5 This change with all capability specs; UI proposal and icon in `docs/ui-proposal/`
- [x] 1.6 `CLAUDE.md`, README from the user's view, `docs/developer.md`, decisions 0001–0006
- [x] 1.6a Concept (German) `docs/konzept/intranet-mcp-konzept.md`, copy of the Claude Doc
- [x] 1.7 Verify: CI green on the pull request
- [x] 1.8 Owner: approve this change (incl. packages of design D9) and the UI proposal (2026-12-10: "implement rebuild-v2")
- [x] 1.9 Owner, after merge: change `harden-repository` locally (ruleset, security, secrets, certificate)

## 2. M2 Core with the fake browser (tests first; adds `IntranetMcp.Fake`)

- [x] 2.1 `SitePattern` parse and validate, `SiteRuleSet.Decide(url)` with specificity, default, built-in blocks
- [x] 2.2 `SiteRuleStore` (`sites.json`, atomic write, change event), import/export JSON
- [x] 2.3 `ToolPermissions` (groups, tools, System fixed) and `EffectiveMode` (most restrictive)
- [x] 2.4 `NavigationGuard`: decide hops, sign-in hosts, `SIGN_IN_NEEDED`
- [x] 2.5 `ApprovalBroker`: coalescing per site, scopes, session exceptions, timeout, pause
- [x] 2.6 `AuditLog` (SQLite): records, query redaction, retention, "now" mode, new sites, CSV export
- [x] 2.7 `IBrowser` contract, `IntranetMcp.Fake`, contract tests
- [x] 2.8 Tools on `IBrowser`: read page, links, document, search, screenshot, list sites, ping; error codes, paging
- [x] 2.9 Coverage gate Core ≥ 80 %

## 3. M3 Browser with Playwright

- [ ] 3.1 `PlaywrightBrowser`: Edge channel, persistent profile, headless, idle close, tab limit, timeouts
- [ ] 3.2 Route-based hop check wired to `NavigationGuard`; sub-resources unchecked
- [ ] 3.3 Main-content extraction script, ReverseMarkdown, absolute links, content selector per rule
- [ ] 3.4 Document download in memory, PdfPig and OpenXml text extraction, 50 MB limit
- [ ] 3.5 Sign-in window flow, auth server allowlist, clear profile
- [ ] 3.6 Tests category `Browser` (local only) against a local test page and a placeholder intranet

## 4. M4 Manager, bridge and UI

- [ ] 4.1 Bridge `IntranetMcp.exe --stdio`, named pipe with user ACL, manager start on demand
- [ ] 4.2 Manager host: MCP server per bridge connection, single instance, Velopack hooks, autostart
- [ ] 4.3 Pages Overview, Sites, Log, Browser, Tools, MCP clients, Settings after the UI proposal
- [ ] 4.4 Approval dialog and toast, coalescing, remember scopes, countdown
- [ ] 4.5 Tray icon with status dot and menu; icons from `docs/ui-proposal/icon/`
- [ ] 4.6 Client setup with backup for Claude Code, Claude Desktop, OpenCode, VS Code
- [ ] 4.7 `tools/Screenshots` and `screenshots.yml`

## 5. M5 Manual and first release

- [ ] 5.1 Manual `docs/manual/` with completeness test
- [ ] 5.2 Prerelease `v2.0.0-rc.1` (after asking the owner), then signed `v2.0.0`
- [ ] 5.3 `openspec archive rebuild-v2`
