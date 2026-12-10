---
description: Apply and audit the GitHub repository setup of trosinde/intranet_scrapper-mcp (ruleset, settings, signing certificate) – owner only, needs gh with admin rights
---

Bring trosinde/intranet_scrapper-mcp to the repository state of the capability `repository-setup` (OpenSpec change
`align-with-mcp-family`) and commit the public signing certificate. This needs admin rights on the repository through
the owner's own `gh` login, so it runs only in a local Claude Code session of the owner, never in a cloud session.

Work step by step and stop at the first failure; report what failed and the exact output.

1. **Preconditions** – check, do not install anything without asking:
   - `pwsh --version` is 7 or later.
   - `gh auth status` shows the account `trosinde`, and
     `gh api repos/trosinde/intranet_scrapper-mcp --jq .permissions.admin` prints `true`.
   - The working tree is clean (`git status --porcelain` is empty) and `build/Setup-Repository.ps1` exists
     (it arrives with PR #9; if `main` does not have it yet, check out `chore/align-with-mcp-family`).
2. **Dry run**: `pwsh ./build/Setup-Repository.ps1 -WhatIf`. Show the owner the list of changes it would make and ask
   for a go before continuing.
3. **Apply**: `pwsh ./build/Setup-Repository.ps1`. It is idempotent. It sets the repository settings, security
   features, Actions settings and the ruleset "main protection", creates the certificate `CN=Intranet MCP Manager`
   (or reuses it), sets the secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD` via stdin, writes
   `build/signing/IntranetMcp.cer` and ends with an audit. Never print, log or commit the PFX or its password.
   Exit code 0 = everything matches; 1 = deviations (they are listed with `DIFF`): report them and stop.
4. **Audit again**: `pwsh ./build/Test-RepositorySetup.ps1` must report only `OK`.
5. **Commit the public certificate** – `main` is now protected, so through a pull request:
   - Read the thumbprint and expiry with
     `pwsh -c "$c = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new('build/signing/IntranetMcp.cer'); '{0} {1:yyyy-MM-dd}' -f $c.Thumbprint, $c.NotAfter"`.
   - In `SECURITY.md` replace the pending thumbprint line with `- SHA-1 thumbprint: <thumbprint>` and add
     `- Valid until: <date>`.
   - Branch `chore/signing-certificate`, commit `build/signing/IntranetMcp.cer` and `SECURITY.md` only
     (check `git status` – no `.pfx` anywhere), push, open a pull request "Add public signing certificate" with
     `gh pr create`, wait for the checks (`gh pr checks --watch`) and tell the owner the PR is ready to merge.
6. **Report**: thumbprint, expiry, audit result, PR link. Remind the owner that a regular release (tag without `-`)
   is now possible and that tags are created only after he says so.
