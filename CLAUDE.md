# Intranet MCP Manager v2

MCP server that lets AI clients read intranet pages (SharePoint, Confluence, Jira, wikis) through the installed
Microsoft Edge with the user's Windows sign-in, plus a WPF tray app (Intranet MCP Manager) that owns the browser and
decides per site: Allowed, Ask or Blocked. Windows only, .NET 10. Clean re-implementation of v1; no v1 code.
Template for structure, stack, workflows, release and repository setup: trosinde/AzDO-mcp, trosinde/SonarQube-mcp,
trosinde/polarion-mcp, trosinde/outlook-mcp (architecture as Outlook MCP: manager + stdio bridge).

## Source of truth
- Specs in `openspec/specs/`; the v2 rebuild (proposal, design D1–D11, milestones) is archived in
  `openspec/changes/archive/2026-12-11-rebuild-v2/`.
- Concept (German, for readers without code): https://claude.ai/artifact/GTeNj3BgUFoFYezmkX6HHD, copy in `docs/konzept/`.
- UI template: https://claude.ai/artifact/1uwL926XoB5RZ2HKxwdadq – copy and mapping to WPF views in
  `docs/ui-proposal/`. Icons: `docs/ui-proposal/icon/`.
- Owner decisions in `docs/decisions/` (German).

## Hard rules
- No admin rights, no UAC. Only HKCU and the user profile.
- All data in `%LOCALAPPDATA%\IntranetMcpData\` (settings, `sites.json`, `audit.db`, `logs\`, `browser-profile\`) –
  never in the program folder (`%LOCALAPPDATA%\IntranetMcp\` is the Velopack install root, deleted on uninstall).
  `INTRANETMCP_DATA` overrides the data folder for tests and manual runs.
- Read only: no tool clicks, types, submits forms or runs client-provided scripts.
- Every top-level navigation hop is decided by the site rules before the request leaves the browser
  (`site-access` spec). Built-in blocks (loopback, link-local, non-http schemes, credentials in URL) are not
  configurable.
- Never log page or document content, search terms, cookies or tokens. Query strings become `?…` in the log.
- No real intranet hosts, page content, names or customer data in code, tests, docs or commits; placeholders
  `https://wiki.example.local`, `contoso.sharepoint.com`, "Max Muster".
- New packages only with a reason in the PR (design D9), versions only in `Directory.Packages.props`. No GPL/AGPL
  (`build/check-licenses.py`).
- stdout of `IntranetMcp.exe` belongs to the MCP transport – diagnostics only to stderr.
- If a rule here conflicts with a spec under `openspec/`: stop and ask.

## Way of working
- Every change starts as an OpenSpec change under `openspec/changes/<name>/`. Code only after the owner approved the
  change. Then feature branch, pull request, stop.
- Before every PR: `openspec validate --all --strict`. After the merge: `openspec archive <change>`.
- Everything in Core: test first, then the implementation. Core has no Windows and no Playwright dependency.
- Decide open points and record them in `docs/decisions/NNNN-<title>.md` (German).
- `main` is protected (ruleset "main protection" after `/setup-repository`): PR required, checks
  `Build and test (Windows)` and `OpenSpec validate` green, squash merge only.

## Build and test
```
dotnet build IntranetMcp.slnx
dotnet test --solution IntranetMcp.slnx --filter-not-trait "Category=Browser"
npx @fission-ai/openspec@1.17.0 validate --all --strict
pwsh build/Build-Manual.ps1 -SkipPdf
```
On WSL/Linux only Core and tests run:
`dotnet test --project tests/IntranetMcp.Tests --filter-not-trait "Category=Browser"`. Do not mix the Windows and the
WSL SDK in the same clone – they overwrite each other's `obj/`.
Tests of category `Browser` need a real Microsoft Edge and run only locally (with Chrome instead:
`INTRANETMCP_TEST_BROWSER_CHANNEL=chrome`).

## CI and release
- `ci.yml`: `Build and test (Windows)` (build, tests, coverage gate Core ≥ 80 %, manual HTML and PDF as artifacts
  `manual-html`, `manual-pdf`), `OpenSpec validate`, `Core tests (Linux) and licences`.
- `screenshots.yml`: renders `docs/manual/images/` from the real Manager views, commits changed images to the PR
  branch as `github-actions[bot]` and starts `ci.yml` on that commit (decision 0008). Pull after such a commit; never
  commit screenshots by hand.
- `release.yml`: tag `vX.Y.Z` → `build/Build-Release.ps1` (tests, self-contained publish, signing, Velopack setup,
  portable zip, manual PDF, `SHA256SUMS.txt`), GitHub release. Tags with `-` are prereleases and may be unsigned.
  Tags only after asking the owner.
- `signing-test.yml`: signed build with a throwaway certificate and tamper check when release scripts change.
- Repository hardening (settings, ruleset, signing secrets): OpenSpec change `harden-repository`, run by the owner in a
  local Claude Code session with `gh` – `build/Setup-Repository.ps1` (audit `build/Test-RepositorySetup.ps1`) or
  `/setup-repository`. Cloud sessions cannot set rulesets or secrets.
- Dependabot only for GitHub Actions; NuGet updates by hand.

## Layout
| Path | What |
|---|---|
| `src/IntranetMcp.Core` | net10.0: names, paths, site rules, permissions, approvals, log, tools on `IBrowser` |
| `src/IntranetMcp.Browser` | Playwright adapter for the installed Edge, PDF and Office text |
| `src/IntranetMcp.Manager` | `IntranetMcpManager.exe`: WPF tray, pipe server, MCP host, Velopack hooks |
| `src/IntranetMcp.Stdio` | `IntranetMcp.exe`: stdio ↔ pipe |
| `src/IntranetMcp.Fake` | in-memory `IBrowser` and test documents; never shipped |
| `tools/Screenshots` | renders the real Manager views with placeholder data for the manual (`screenshots.yml`) |
| `tests/IntranetMcp.Tests` | unit and contract tests (fake browser; Playwright in category `Browser`) |
| `build/` | release, manual, signature check, repository setup, coverage gate, licence check |
| `docs/manual/` | user manual (English), shipped as PDF |
| `docs/ui-proposal/` | UI proposal copy, icons |
| `docs/decisions/` | decisions (German) |

## Language
Everything in English: UI, server messages, manual, README, code, comments, OpenSpec, commits and PRs (decision 0001).
