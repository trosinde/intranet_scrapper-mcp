## 0. Spike

- [x] 0.1 `spikes/windows-sign-in` on the company laptop with one on-prem URL and one SharePoint Online URL
- [x] 0.2 Decide from the results (design "Spike results"): no list from the site rules, headless stays
- [x] 0.3 Owner approved the smaller scope

## 1. Decision and docs

- [x] 1.1 `docs/decisions/0012-windows-anmeldung-ueber-intranet-zone.md` (German), pointer in 0003
- [x] 1.2 Manual (`manager.md`, `getting-started.md`, `troubleshooting.md`), README, concept, changelog

## 2. Core and adapter (tests first)

- [x] 2.1 `SignInStart`: start URL of a rule and of a log row
- [x] 2.2 `ERR_INVALID_AUTH_CREDENTIALS` becomes `SIGN_IN_NEEDED`; unit test and browser test (page and download)
- [x] 2.3 Edge without HTTP/2 (design W6)

## 3. Manager

- [x] 3.1 "Sign in…" per rule on the Sites page and for the selected row in the Log
- [x] 3.2 Browser page: warning at "Windows sign-in for", text of the section "Sign-in"
- [x] 3.3 Screenshots via `screenshots.yml`

## 4. Check on the owner's company laptop

- [x] 4.1 On-prem site through the product's adapter, several calls in a row: no sign-in window, no `ERR_UNEXPECTED`
- [x] 4.2 SharePoint Online through the product's adapter with a fresh profile: no sign-in window
- [ ] 4.3 "Sign in…" from the Sites page and from the Log opens at the right address (not checked by hand before archiving)

## 5. Close

- [x] 5.1 `openspec validate --all --strict`
- [x] 5.2 Owner: review and merge
- [x] 5.3 After the merge: `openspec archive windows-sign-in-from-site-rules`, delete `spikes/windows-sign-in`
