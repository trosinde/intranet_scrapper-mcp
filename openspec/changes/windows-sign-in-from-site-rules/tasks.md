## 0. Spikes (before any product code)

- [ ] 0.1 Owner runs `spikes/windows-sign-in` on the company laptop with one on-prem URL and one SharePoint Online URL
      (`node spike.mjs --onprem … --spo …`) and pastes `results.json` into the pull request
- [ ] 0.2 Decide from the result table in `spikes/windows-sign-in/README.md`: headless or visible-minimised (W6),
      Entra host needed (W5), company policy present (risk); update design, spec and tasks if the result says so
- [ ] 0.3 Code starts only after 0.2 and the owner's approval

## 1. Decision and docs

- [ ] 1.1 `docs/decisions/0012-windows-anmeldung-aus-seitenregeln.md` (German): list from site rules, Entra host, no
      delegation, restart on change, "Sign in…" as fallback; pointer in 0003
- [ ] 1.2 Manual (`manager.md`, `getting-started.md`, `troubleshooting.md`), README: Windows sign-in works by itself
      for sites on Allowed or Ask, including SharePoint Online with Windows sign-in

## 2. Core (tests first)

- [ ] 2.1 `WindowsSignInList.Build(rules, settings)`: Allowed and Ask hosts, wildcards kept, port and path dropped,
      Blocked never, fixed blocks never, Entra host always, manual hosts added, sorted and without duplicates
- [ ] 2.2 `SIGN_IN_NEEDED` text for hosts without a rule (design W2)
- [ ] 2.3 Coverage Core ≥ 80 %

## 3. Adapter and manager

- [ ] 3.1 `PlaywrightBrowser`: `--auth-server-allowlist` from `WindowsSignInList`, always set
- [ ] 3.2 Compare before each navigation, restart when the list changed (design W3); browser test with two lists
- [ ] 3.3 Row action "Sign in…" on the Sites page and in the Log, start URL from the rule or the logged URL (design W7)
- [ ] 3.4 Browser page: effective list read-only, field renamed "Also send Windows sign-in to"; screenshots via
      `screenshots.yml`

## 4. Check on the owner's company laptop

- [ ] 4.1 On-prem site with a rule on Allowed: `intranet_read_page` succeeds headless, no sign-in window
- [ ] 4.2 SharePoint Online page and document: succeeds headless after "Clear sign-ins and cookies", no sign-in window
- [ ] 4.3 If 4.2 fails headless but works visible: visible-minimised start (design W6), record in 0012
- [ ] 4.4 Blocked host and host without a rule get no Windows sign-in (server log or test site with Negotiate)

## 5. Close

- [ ] 5.1 `openspec validate --all --strict`
- [ ] 5.2 Owner: review and merge
- [ ] 5.3 After the merge: `openspec archive windows-sign-in-from-site-rules`, delete `spikes/windows-sign-in`
