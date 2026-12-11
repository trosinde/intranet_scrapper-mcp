# Proposal

## Why

The manual's screenshots and PDF still need hand work. `screenshots.yml` only uploads the rendered images as an
artifact: someone has to download them and commit them to `docs/manual/images/`. The PDF exists only after a release
tag, so nobody sees the finished manual before it ships. Both steps get forgotten and make the manual lag behind the
UI.

## What Changes

- `screenshots.yml` commits the rendered images to the pull request branch when they differ from the committed ones,
  and then starts `ci.yml` on the new commit so the required checks report on it.
- The screenshot fixture renders the same pixels on every run: fixed clock and fixed placeholder Edge version instead
  of the run's time and the runner's Edge. Otherwise every run would produce a new commit.
- `ci.yml` builds the manual as HTML **and PDF** on every push and pull request and uploads the PDF as artifact
  `manual-pdf`.
- Fork pull requests get no commit (no write token); the workflow uploads the artifact and says so in the job summary.

Out of scope: publishing the manual anywhere other than release assets and CI artifacts (no GitHub Pages), screenshots
of the approval toast or the sign-in window, changes to `release.yml` (it keeps building its own PDF with the release
version), NuGet or other package changes.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `packaging`: requirement **Manual** – PDF built in CI, not only in the release; new requirement **Manual
  screenshots** – rendered and committed automatically, deterministic. The capability is still part of the
  unarchived change `rebuild-v2`; this change is archived after it.

## Impact

- `.github/workflows/screenshots.yml`: permissions `contents: write` and `actions: write` (only this workflow), commit
  step, dispatch of `ci.yml`.
- `.github/workflows/ci.yml`: manual step without `-SkipPdf`, artifact `manual-pdf`. Its token stays `contents: read`.
- `tools/Screenshots/Fixture.cs` (and `Program.cs` if needed): fixed time and Edge version.
- `CLAUDE.md`, `docs/decisions/0008-*.md` (German): new way of working for screenshots and PDF.
- Repository ruleset unchanged: the dispatched `ci.yml` run reports the required checks on the bot commit.
