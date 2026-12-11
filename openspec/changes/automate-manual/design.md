# Design

## Context

- `screenshots.yml` runs `tools/Screenshots` on `windows-latest` for pull requests that touch
  `src/IntranetMcp.Manager/**`, `tools/Screenshots/**` or the workflow, and uploads `docs/manual/images/*.png` as
  artifact `screenshots`. Token `contents: read`. Images are committed by hand.
- `ci.yml` builds the manual with `build/Build-Manual.ps1 -SkipPdf` (HTML only). `Build-Manual.ps1` already prints the
  PDF with headless Microsoft Edge; Edge is installed on `windows-latest`. `release.yml` builds the PDF via
  `Build-Release.ps1`.
- The renders are not reproducible today: `tools/Screenshots/Fixture.cs` writes audit records relative to
  `DateTimeOffset.Now` (the Log page shows absolute times), and `BrowserViewModel.FindEdgeVersion()` reads the runner's
  `msedge.exe` (two runs showed `158.0.4370.61` and `158.0.4370.45`). An automatic commit would follow every run.
- `main` is protected by a ruleset with required checks `Build and test (Windows)` and `OpenSpec validate`. Pushes made
  with `GITHUB_TOKEN` do not start `pull_request` or `push` workflows, so a bot commit would have no checks and block
  the merge.
- The capability `packaging` lives in the unarchived change `rebuild-v2`; `openspec/specs/` has only
  `repository-setup`.

## Goals / Non-Goals

**Goals:**
- Screenshots in `docs/manual/images/` follow the UI without hand work.
- A reviewable PDF for every push and pull request.
- Pull requests with a bot commit stay mergeable under the existing ruleset.

**Non-Goals:**
- Publishing the manual (GitHub Pages or similar).
- Changing `release.yml` or the release PDF.
- New NuGet packages or third-party actions beyond those already used.

## Decisions

### D1 Commit with `GITHUB_TOKEN`, then dispatch `ci.yml`

`screenshots.yml` gets `contents: write` and `actions: write` (only this workflow). After rendering it runs
`git status --porcelain docs/manual/images`; with changes it commits as `github-actions[bot]` ("Manual: update
screenshots") to the head branch and runs `gh workflow run ci.yml --ref <head branch>`. `workflow_dispatch` is the
documented exception that `GITHUB_TOKEN` may trigger; its check runs attach to the head commit, so the ruleset sees
`Build and test (Windows)` and `OpenSpec validate` on it.

The commit itself does not start `screenshots.yml` again (`GITHUB_TOKEN` push), so there is no loop; a later human push
renders again and finds no difference.

Alternatives: a PAT or deploy key as secret (push triggers everything, but a long-lived secret with write access to
the repository and one more thing for the owner to rotate – rejected); a GitHub App (same, more setup – rejected);
render inside `ci.yml` and fail when images differ (still hand work – rejected); push to a separate branch and open a
PR (noise, two PRs per UI change – rejected).

### D2 Only for pull requests of this repository

The commit step runs only if `github.event.pull_request.head.repo.full_name == github.repository`. Fork PRs have a
read-only token; they keep the artifact and get a line in the job summary. `workflow_dispatch` on a branch commits to
that branch with the same check; on `main` it does not commit (protected), only uploads.

### D3 Checkout of the head branch

`actions/checkout` with `ref: ${{ github.head_ref }}` instead of the merge commit, so the commit lands on the PR branch
and contains only the images. Concurrency group per branch with `cancel-in-progress: true` stays; the push uses
`git push origin HEAD:<branch>` and fails (no force) if the branch moved meanwhile – the next run of the newer commit
renders again.

### D4 Fixed time and Edge version in the fixture

The fixture registers a fixed `TimeProvider` (placeholder date 2026-11-12 09:30, local time of the runner = UTC) and
writes the audit records relative to it; the Manager's view models already take `TimeProvider` from DI. The Edge
version becomes an injectable value in `BrowserViewModel` (default: read `msedge.exe` as today); the fixture sets
`Microsoft Edge 140.0.0.0`. The footer version stays from the last tag; it changes only with a release.

Alternative: compare images with a pixel tolerance instead of making them deterministic – rejected: the visible text
(times) would still change.

### D5 PDF in `ci.yml`

The step "Build manual" drops `-SkipPdf` and uploads `artifacts/manual/IntranetMcp-Manual.pdf` as `manual-pdf` next to
`manual-html`. Cost: about 10 s of headless Edge. Edge missing on the runner fails the step – wanted, the release
needs it too.

### D6 Archive order

The delta modifies `packaging`, which exists only after `rebuild-v2` is archived. `automate-manual` is archived after
`rebuild-v2` (task 5.3 there). Recorded in decision 0008.

## Risks / Trade-offs

- [Runner image changes fonts or ClearType] → One extra screenshot commit after the image update; acceptable and
  visible in the PR.
- [`actions: write` lets the workflow start other workflows] → Only `ci.yml` is dispatched, by name; the workflow runs
  only on PRs of this repository and on manual dispatch.
- [Bot commit surprises a contributor with local work] → Their next push is rejected as non-fast-forward; `git pull`
  fixes it. Mentioned in `CONTRIBUTING.md` and `CLAUDE.md`.
- [Dispatched CI does not show in the PR's check list under "pull_request"] → The ruleset matches check names on the
  head commit, not the event; verified in task 3.3 on a real PR before merge.
