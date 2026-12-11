## Context

`tests/IntranetMcp.Tests/PlaywrightBrowserTests.cs` holds two test classes of category `Browser`:
`PlaywrightBrowserContractTests` (the shared `BrowserContract` against Edge) and `PlaywrightBrowserTests` (adapter
details: downloads, redirects, guard per hop, profile, sign-in window). Both use `LocalWeb` / `TestServer`, an HTTP
server on loopback. The channel is `msedge` unless `INTRANETMCP_TEST_BROWSER_CHANNEL` says otherwise.
`Calls_wait_for_the_sign_in_window` opens a visible window; it skips only on Linux without `DISPLAY`.

## Decisions

### B1 – Own job, not a step in `Build and test (Windows)`

A separate job `Browser tests (Windows)`. A flaky browser test must not block the required Windows check, and the
result is visible on its own. Runs in parallel, so the total CI time grows little.

### B2 – Edge of the runner, no Playwright browser download

The adapter uses the installed Edge (decision 0003). The job uses the same: no `playwright install`. The job prints
the Edge version (`(Get-Item "${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe").VersionInfo`) so a
failure after a runner image update can be traced.

### B3 – Coverage of the adapter is shown, not gated

The job measures coverage and prints the line rate of `IntranetMcp.Browser` in the job summary
(`build/coverage-gate.ps1 -Package IntranetMcp.Browser -Minimum 0`). A gate follows only when the owner sets a value
after a few runs. The Core gate (≥ 80 %) stays in `Build and test (Windows)` unchanged.

### B4 – Not required at first

The ruleset "main protection" keeps its two required checks. After about ten green runs on `main` without a failure
the owner can add `Browser tests (Windows)` to the required checks (`build/Setup-Repository.ps1`, separate change or
owner step). Cloud sessions cannot change rulesets.

### B5 – No retries

A retry hides a race in the adapter. A failing test is a defect or a test to fix, not something to run again.

### B6 – Sign-in window test runs on the runner

The Windows runner has an interactive desktop; the test runs there. If it turns out it cannot open a visible window,
the test gets a skip with the reason "no interactive desktop" on CI (`GITHUB_ACTIONS=true` and no desktop), not a
general skip.

### B7 – Not in this change

- Linux with Chrome (`INTRANETMCP_TEST_BROWSER_CHANNEL=chrome` on `ubuntu-latest`): possible later, the product runs
  only on Windows with Edge.
- Tests against a real intranet, Windows domain sign-in, Entra ID with MFA: not possible on GitHub-hosted runners,
  stay manual (manual test list in the manual).

## Risks

- Edge on the runner changes with the image: a failure can come from an Edge update. Mitigation: version in the log,
  job not required at first (B4).
- Timing on shared runners: tests with timeouts (`SlowGuard`, sign-in wait) can be slow. Mitigation: no retries, fix
  timeouts in the test if they fail.
