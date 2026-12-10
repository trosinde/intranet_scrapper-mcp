## ADDED Requirements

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
The user manual SHALL be Markdown in `docs/manual/`, built to HTML in CI and to PDF in the release, and describe every
tool, every page, the site rules and every error code.

#### Scenario: Tool without manual entry
- **WHEN** a tool is added without a manual section
- **THEN** the manual completeness test fails
