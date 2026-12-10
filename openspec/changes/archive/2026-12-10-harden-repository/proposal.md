## Why

trosinde/intranet_scrapper-mcp is public and unprotected: anyone with write access can push to `main`, merge
commits and rebase merges are allowed, secret scanning and Dependabot security updates are off, and there is no
signing certificate, so regular releases fail. The other MCP servers (AzDO, Polarion, Outlook) are hardened to one
desired state. Applying it needs admin rights through the owner's own `gh` login, which a cloud session does not
have – so it is a change of its own that the owner runs in a local Claude Code session.

## What Changes

- Repository settings like trosinde/AzDO-mcp: squash merge only, delete branch after merge, wiki/projects/discussions off.
- Security features: Dependabot security updates, secret scanning with push protection, private vulnerability reporting.
- Actions settings: read-only default token, workflows cannot approve pull requests, approval for first-time contributors.
- Ruleset "main protection": pull request required, checks `Build and test (Windows)` and `OpenSpec validate`
  required, no force push, no deletion, squash only, admin bypass only through a pull request.
- Own self-signed code signing certificate `CN=Intranet MCP Manager`; PFX and password only as repository secrets;
  public part `build/signing/IntranetMcp.cer` and its thumbprint in `SECURITY.md` through a pull request.
- Audit that proves the state and detects later manual changes.

The scripts already exist (`build/Setup-Repository.ps1`, `build/RepositoryState.ps1`,
`build/Test-RepositorySetup.ps1`, command `/setup-repository`) and arrive with the foundation pull request.
This change applies them; no code changes are expected.

## Capabilities

### New Capabilities
- `repository-setup`: desired GitHub repository state, applied and audited by script.

### Modified Capabilities
- none

## Impact

- GitHub settings of trosinde/intranet_scrapper-mcp, two repository secrets, one pull request with the public
  certificate.
- After this change regular release tags (`vX.Y.Z`) can be signed; until then only prereleases (`-rc`) build.
- From then on `main` only changes through green pull requests – also for the owner.

## Out of scope

- Releases and tags (milestone M5 of `rebuild-v2`).
- A CA-issued certificate (possible later by replacing the two secrets).
- Branch protection for other branches, CODEOWNERS, required reviews (single maintainer).

## Who runs it

The owner, in a **local** Claude Code session with `gh` logged in as `trosinde` (admin on the repository) and
PowerShell 7. Cloud sessions cannot set rulesets or secrets.
