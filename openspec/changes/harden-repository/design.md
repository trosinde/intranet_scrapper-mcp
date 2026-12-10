## Context

The desired values were read from trosinde/AzDO-mcp with the GitHub API on 2026-12-08 and are kept in
`build/RepositoryState.ps1`; the scripts are the newest family version (Polarion MCP → Outlook MCP), adapted to
this repository. AzDO MCP itself was configured by hand; the script is the reproducible form of the same state.

## Goals / Non-Goals

Goals: the same protection as the sibling repositories, idempotent, auditable, no secret on disk or in a log.
Non-goals: new settings beyond the family state.

## Decisions

### H1 Order: merge the foundation first, then harden
The scripts and the CI with the required check names come with the foundation pull request. Hardening before that
merge would require checks the repository does not have yet on `main` and would block the foundation itself.

### H2 Script instead of clicking
`Setup-Repository.ps1` sets everything through `gh api`, `-WhatIf` shows the plan first, `Test-RepositorySetup.ps1`
proves the result read-only and later finds manual changes. Alternative: GitHub UI by hand like AzDO – not
repeatable, not auditable.

### H3 Own certificate per server
`CN=Intranet MCP Manager`, RSA 3072, SHA-256, 3 years, created in memory, PFX and random password only through
stdin into `gh secret set`. Not shared with the other servers, so one leaked key does not affect the others.
Alternative: one family certificate – simpler, larger blast radius.

### H4 Public certificate through a pull request
After the ruleset is active, `build/signing/IntranetMcp.cer` and the thumbprint in `SECURITY.md` go to `main`
through a pull request on branch `chore/signing-certificate`, like any other change.

## Risks / Trade-offs

- Owner locks himself out of direct pushes → intended; the bypass works only through a pull request.
- A required check is renamed later → merges block; rename in `RepositoryState.ps1` and re-run the setup.
- Secret scanning push protection may block a push with a false positive → resolve in the GitHub UI.
