## 1. Decision and docs

- [ ] 1.1 `docs/decisions/0010-browser-tests-in-ci.md` (German): own job, Edge of the runner, not required at first,
      no retries, what stays manual
- [ ] 1.2 `CLAUDE.md` (Build and test) and `docs/developer.md`: browser tests run in CI job `Browser tests (Windows)`
      and locally

## 2. CI job

- [ ] 2.1 `.github/workflows/ci.yml`: job `Browser tests (Windows)` on `windows-latest`, timeout 20 minutes, restore,
      build, print Edge version, `dotnet test --solution IntranetMcp.slnx -c Release --no-build
      --filter-trait "Category=Browser" --coverage --coverage-output-format cobertura --report-xunit-trx
      --results-directory TestResults`
- [ ] 2.2 Annotate failed tests (same step as in `Build and test (Windows)`)
- [ ] 2.3 Coverage of `IntranetMcp.Browser` in the job summary (`build/coverage-gate.ps1 -Package IntranetMcp.Browser
      -Minimum 0`; extend the script with `$env:GITHUB_STEP_SUMMARY` output if missing)
- [ ] 2.4 Artifact `browser-test-results` (TRX, coverage), `if: always()`
- [ ] 2.5 If the sign-in window test cannot open a window on the runner: skip with reason on CI only (design B6)

## 3. Check

- [ ] 3.1 Three green runs of the new job on the pull request (one with a changed adapter file); record duration and
      Edge version in the pull request
- [ ] 3.2 `openspec validate --all --strict`
- [ ] 3.3 Owner: review and merge; later make the check required (design B4)
- [ ] 3.4 After the merge: `openspec archive add-browser-tests-to-ci`
