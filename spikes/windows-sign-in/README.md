# Spike: Windows sign-in from the site rules

Throwaway spike for OpenSpec change `windows-sign-in-from-site-rules` (pull request #16). Not part of the product, not
built or run by CI. Delete the folder when the change is archived.

It answers the open points of the design on a real company laptop: whether Edge, started by Playwright with a fresh
profile, signs in by itself with the Windows account – on-prem and SharePoint Online, headless and visible-minimised,
with and without the Entra host – and whether a company policy or the join state changes that.

**Done on 12 Dec 2026.** Results and the decision are in the `design.md` of the change; the table at the end describes the
first version of the change, which was dropped.

## Run (Windows, company network or VPN, no admin rights)

```
cd spikes\windows-sign-in
npm install
node spike.mjs --onprem https://<on-prem site>/ --spo https://<tenant>.sharepoint.com/sites/<site>
```

Takes about a minute. The console shows hosts and the result per variant; `results.json` has the same without hosts
(url1, url2, …) and no page content – paste that into the pull request.

| Variant | Browser | `--auth-server-allowlist` |
|---|---|---|
| A | headless | none (v2.1 today) |
| B | headless | site host + `autologon.microsoftazuread-sso.com` (the change) |
| C | visible, minimised | as B |
| D | headless | site host only (SharePoint URLs only) |

## Reading the result

| Result | Consequence for the change |
|---|---|
| on-prem: A fails, B works | confirms the cause and the fix (design W1) |
| SharePoint: B works | headless stays (W6), Entra host in the list |
| SharePoint: B fails, C works | visible-minimised start (W6, task 4.3) |
| SharePoint: B works, D fails | the Entra host is needed (W5) |
| SharePoint: B and D work | sign-in via the Windows account (PRT); Entra host harmless, stays |
| SharePoint: B and C fail | silent sign-in not possible with a separate profile → "Sign in…" once, or rethink |
| Policy `AuthServerAllowlist` set | the company list wins over the flag; the Browser page must show it |
