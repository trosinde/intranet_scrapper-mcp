## Why

The tests of category `Browser` (Playwright adapter against a real Microsoft Edge and a local test web server) run only
on the developer machine. CI excludes them with `--filter-not-trait "Category=Browser"`. A change to the adapter
(`src/IntranetMcp.Browser`) can therefore be merged without one run against a real browser, and the Core coverage
gate does not see the adapter at all.

This is not a limit of the GitHub-hosted runners: `windows-latest` has Microsoft Edge installed and an interactive
desktop (the screenshot workflow already renders WPF windows there). The tests use only a local HTTP server on
loopback, no intranet, no Kerberos and no Entra ID.

What stays out of CI because the runners cannot do it: a real intranet, Windows sign-in to a company domain, Entra
sign-in with MFA. These remain manual tests.

## What Changes

- New job `Browser tests (Windows)` in `.github/workflows/ci.yml` on `windows-latest`: builds the solution and runs
  only `--filter-trait "Category=Browser"` against the installed Edge (channel `msedge`).
- The job writes the Edge version and the results (TRX) as artifact `browser-test-results` and annotates failed tests
  as the Windows job does.
- Line coverage of `IntranetMcp.Browser` is measured in that job and printed in the job summary. No gate in this
  change (design B3).
- The job is not a required check of the ruleset at first. The owner makes it required after it has been stable
  (design B4).
- No retries of failed browser tests (design B5).
- Requirement `CI checks` (capability `packaging`) is changed: browser tests run in CI in their own job.
- `CLAUDE.md` and `docs/developer.md` say that browser tests run in CI and locally.
- Decision `docs/decisions/0010-browser-tests-in-ci.md` (German).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `packaging`: requirement `CI checks` – browser tests in their own CI job.

## Impact

- `.github/workflows/ci.yml` (new job), `CLAUDE.md`, `docs/developer.md`, `docs/decisions/0010-…`.
- No product code, no new packages (coverage and Playwright are already referenced).
- CI time: one more Windows job in parallel, expected 5–10 minutes.
- Ruleset: unchanged by this change; making the check required is a later owner step with `/setup-repository`.
