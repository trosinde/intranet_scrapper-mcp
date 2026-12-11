# Tasks

## 1. Deterministic screenshots

- [x] 1.1 `BrowserViewModel`: Edge version injectable (default unchanged: read `msedge.exe`)
- [x] 1.2 `tools/Screenshots/Fixture.cs`: fixed `TimeProvider` in DI, audit records relative to it, Edge version
      `Microsoft Edge 140.0.0.0`
- [x] 1.3 `screenshots.yml`: render twice in one run and fail if the two sets differ (byte compare) – the automated
      test for requirement "Deterministic screenshots"

## 2. Commit from `screenshots.yml`

- [x] 2.1 Checkout of the head branch (`github.head_ref`), permissions `contents: write`, `actions: write`
- [x] 2.2 Commit step: only for same-repository PRs and dispatch on a branch other than `main`; only when
      `docs/manual/images` changed; author `github-actions[bot]`; push without force
- [x] 2.3 After a commit: `gh workflow run ci.yml --ref <branch>`; job summary names the commit or why none was made
- [x] 2.4 Fork PRs and `main`: upload only, summary line

## 3. PDF in CI

- [x] 3.1 `ci.yml`: `Build-Manual.ps1` without `-SkipPdf`, artifact `manual-pdf`
- [x] 3.2 Verify on this PR: artifact `manual-pdf` opens and shows all chapters with images
- [x] 3.3 Verify on this PR: a changed label produces a bot commit, CI runs on it, required checks are green on the
      new head, a second run makes no commit

## 4. Docs

- [x] 4.1 `CLAUDE.md` (CI and release), `CONTRIBUTING.md`: screenshots and PDF are automatic; pull after a bot commit
- [x] 4.2 Decision `docs/decisions/0008-handbuch-automatisch.md` (German): D1 commit with `GITHUB_TOKEN` + dispatch, D6
      archive order
- [ ] 4.3 `openspec validate --all --strict`; after the merge archive this change after `rebuild-v2`
