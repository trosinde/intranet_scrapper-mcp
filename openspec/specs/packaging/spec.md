# packaging Specification

## Purpose
How Intranet MCP is built, checked and shipped: CI checks, signed release assets, installation without admin rights, and the user manual with its screenshots and PDF.

## Requirements

### Requirement: CI checks
`.github/workflows/ci.yml` SHALL run on push to `main`, on pull requests and manually with the jobs
`Build and test (Windows)`, `OpenSpec validate` and `Core tests (Linux) and licences`, token permission
`contents: read`. Tests of category `Browser` SHALL NOT run in CI.

#### Scenario: Failing test
- **WHEN** a pull request makes a Core test fail
- **THEN** `Build and test (Windows)` fails and the pull request cannot be merged

### Requirement: Release assets
A tag `vX.Y.Z` SHALL build with `build/Build-Release.ps1` and publish a GitHub release with the Velopack per-user setup
`IntranetMcp-win-Setup.exe`, `IntranetMcp-<v>-portable.zip`, `IntranetMcp-Manual-<v>.pdf`, the Velopack update files
and `SHA256SUMS.txt`. The self-contained win-x64 publish SHALL contain the Playwright driver folder `.playwright`.

#### Scenario: Prerelease tag
- **WHEN** tag `v2.0.0-rc.1` is pushed
- **THEN** a prerelease with all mandatory assets is published

### Requirement: Signed release
`IntranetMcpManager.exe`, `IntranetMcp.exe` and `IntranetMcp.Browser.dll` SHALL be signed with the certificate from
the secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD`. Regular releases without the secret SHALL fail; tags with
`-` MAY be unsigned.

#### Scenario: Missing certificate
- **WHEN** tag `v2.0.0` is pushed and `SIGNING_PFX_BASE64` is not set
- **THEN** the release workflow fails before building

### Requirement: No admin rights
Setup and portable zip SHALL install and run without administrator rights; the setup SHALL install per user under
`%LOCALAPPDATA%\IntranetMcp\`. The portable zip SHALL NOT update itself.

#### Scenario: Standard user
- **WHEN** a standard user runs the setup
- **THEN** no UAC prompt appears and the manager starts

### Requirement: Manual
The user manual SHALL be Markdown in `docs/manual/`, built to HTML and PDF in CI on every push and pull request and to
PDF in the release, and describe every tool, every page, the site rules and every error code. CI SHALL upload the PDF
as artifact `manual-pdf`.

#### Scenario: Tool without manual entry
- **WHEN** a tool is added without a manual section
- **THEN** the manual completeness test fails

#### Scenario: PDF for review
- **WHEN** a pull request changes a chapter of `docs/manual/`
- **THEN** the run of `Build and test (Windows)` has an artifact `manual-pdf` with the changed chapter

### Requirement: Manual screenshots
The screenshots in `docs/manual/images/` SHALL be rendered from the real Manager views with placeholder data on a
Windows runner whenever the Manager or the renderer changes, and committed to the pull request branch when they
differ. A run without visible change SHALL NOT commit. Committing SHALL NOT start the screenshot workflow again.

#### Scenario: UI change
- **WHEN** a pull request of this repository changes a label on the page Sites
- **THEN** a commit by the workflow updates `docs/manual/images/page-sites.png` on that branch

#### Scenario: No change
- **WHEN** a pull request changes Manager code without visible effect
- **THEN** the workflow makes no commit

#### Scenario: Pull request from a fork
- **WHEN** the pull request comes from a fork
- **THEN** no commit is made and the images are only uploaded as artifact `screenshots`

### Requirement: Deterministic screenshots
Rendering the screenshots twice from the same commit SHALL produce identical files: time, dates and the Edge version
shown SHALL come from fixed placeholder values, not from the run.

#### Scenario: Two runs
- **WHEN** the screenshot workflow runs twice on the same commit on different days
- **THEN** both runs produce byte-identical images

### Requirement: Checks after a screenshot commit
After a screenshot commit the workflow SHALL start `ci.yml` on the pull request branch, so the required checks report
on the new head commit and the pull request stays mergeable.

#### Scenario: Required checks on the bot commit
- **WHEN** the workflow pushed a screenshot commit
- **THEN** `Build and test (Windows)` and `OpenSpec validate` run on that commit

### Requirement: Updates
The installed Manager SHALL check the GitHub releases of `trosinde/intranet_scrapper-mcp` silently at start and every
six hours while it runs and SHALL show the result in the footer. It SHALL install an update only after the user
confirms; before the swap it SHALL close Edge, and it SHALL restart in the tray. The portable zip and development
builds SHALL NOT check.

#### Scenario: Update available
- **WHEN** a newer release exists
- **THEN** the footer shows "Update available (<version>)" and **Install update**

#### Scenario: User declines
- **WHEN** the user clicks **Install update** and answers No
- **THEN** nothing is downloaded and the footer still shows the update

#### Scenario: Portable copy
- **WHEN** the Manager runs from the portable zip
- **THEN** it never checks and the footer shows "Updates: portable version"

### Requirement: Update channel
A prerelease installation (version with `-`) SHALL also consider prereleases; a regular installation SHALL NOT.

#### Scenario: Regular installation
- **WHEN** 0.2.0 is installed and 0.3.0-rc.1 is released
- **THEN** the footer shows "Updates: up to date"

#### Scenario: Release candidate follows release candidates
- **WHEN** 0.3.0-rc.1 is installed and 0.3.0-rc.2 is released
- **THEN** 0.3.0-rc.2 is offered
