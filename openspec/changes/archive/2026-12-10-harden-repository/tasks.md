> Run in a **local** Claude Code session in a clone of trosinde/intranet_scrapper-mcp, with `gh` logged in as
> `trosinde`. Work step by step, stop at the first failure and report the exact output. Never print, log or commit
> the PFX or its password. Ask the owner before every step marked **(ask)**.

## 1. Preconditions

- [x] 1.1 Pull request #1 (`rebuild-v2-foundation`) is merged; `git switch main && git pull` shows
      `build/Setup-Repository.ps1` and this change folder
- [x] 1.2 `pwsh --version` is 7 or later
- [x] 1.3 `gh auth status` shows `trosinde`; `gh api repos/trosinde/intranet_scrapper-mcp --jq .permissions.admin` prints `true`
- [x] 1.4 `git status --porcelain` is empty

## 2. Small fix before running

- [x] 2.1 In `.claude/commands/setup-repository.md` replace the change name `align-with-mcp-family` with
      `harden-repository`, and in step 1 point to this change instead of the foundation PR (the cloud session could
      not edit `.claude/`)
- [x] 2.2 Commit on branch `chore/harden-repository-command`, push, `gh pr create --fill`, wait for
      `gh pr checks --watch`, squash-merge with `gh pr merge --squash --delete-branch` **(ask)**

## 3. Apply

- [x] 3.1 Dry run: `pwsh ./build/Setup-Repository.ps1 -WhatIf` – show the owner the list of changes **(ask)**
- [x] 3.2 Apply: `pwsh ./build/Setup-Repository.ps1` – settings, security features, Actions settings, ruleset
      "main protection", certificate `CN=Intranet MCP Manager`, secrets `SIGNING_PFX_BASE64` and
      `SIGNING_PFX_PASSWORD`, `build/signing/IntranetMcp.cer`; exit code must be 0
- [x] 3.3 Audit: `pwsh ./build/Test-RepositorySetup.ps1` – every line `OK`, exit code 0
- [x] 3.4 `gh secret list -R trosinde/intranet_scrapper-mcp` lists both signing secrets
- [x] 3.5 No `.pfx` file anywhere: `git status --porcelain` shows only `build/signing/IntranetMcp.cer`

## 4. Prove the protection

- [x] 4.1 `gh api repos/trosinde/intranet_scrapper-mcp/rulesets --jq '.[].name'` prints exactly `main protection`
- [x] 4.2 A direct push to `main` is rejected: `git commit --allow-empty -m "probe"` on `main`,
      `git push origin main` must fail with a ruleset message; then `git reset --hard origin/main`
- [x] 4.3 `gh api repos/trosinde/intranet_scrapper-mcp/private-vulnerability-reporting --jq .enabled` prints `true`

## 5. Public certificate through a pull request

- [x] 5.1 Thumbprint and expiry:
      `pwsh -c "$c = [System.Security.Cryptography.X509Certificates.X509Certificate2]::new('build/signing/IntranetMcp.cer'); '{0} {1:yyyy-MM-dd}' -f $c.Thumbprint, $c.NotAfter"`
- [x] 5.2 In `SECURITY.md` replace the "pending" line with `- SHA-1 thumbprint: <thumbprint>` and add `- Valid until: <date>`
- [x] 5.3 Branch `chore/signing-certificate`, commit only `build/signing/IntranetMcp.cer` and `SECURITY.md`, push,
      `gh pr create --title "Add public signing certificate" --fill`, `gh pr checks --watch`
- [x] 5.4 Squash-merge **(ask)** – proves that the owner can merge his own pull request without bypass

## 6. Close

- [x] 6.1 Report to the owner: thumbprint, expiry, audit result, PR links; regular release tags are now possible
      (tags only after he says so)
- [x] 6.2 `openspec archive harden-repository` on a branch, pull request, merge **(ask)**
