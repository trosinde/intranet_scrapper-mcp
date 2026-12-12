## Context

`PlaywrightBrowser.LaunchOptions` passes `--auth-server-allowlist` only when `BrowserSettings.WindowsSignInFor` is
not empty (default: empty). Without that flag Edge sends Negotiate/NTLM only to hosts in the Windows intranet zone.
Site rules live in `sites.json` (`site-access` spec); every top-level hop is checked against them before the request
leaves the browser. The list of sign-in hosts (`SignInHosts`, default `login.microsoftonline.com`,
`login.windows.net`, `login.live.com`) only says which hosts may be an intermediate hop.

## Decisions

### W1 – The list follows the site rules

Effective list = hosts of rules on Allowed or Ask ∪ `autologon.microsoftazuread-sso.com` ∪ "Windows sign-in for".
A rule `host[:port][/path]` contributes `host`; a wildcard rule `*.example.local` contributes `*.example.local`
(Edge's pattern syntax is the same). Port and path are dropped because the flag works per host. Built in, not
configurable: hosts of the fixed blocks (loopback, link-local) are never added, even from the manual field.

Rejected: `*` as in v1 – would send the Windows sign-in to hosts without a rule that a sub-resource points to.
Rejected: only Allowed – sites on Ask are sites the user wants to use after a confirmation; without the Windows
sign-in they fail after the confirmation.

### W2 – Hosts without a rule

A site without a rule (default Ask) that the user allows once or for the session gets no Windows sign-in unless Edge
puts it in the intranet zone. If it then needs a sign-in, the error `SIGN_IN_NEEDED` says: "Set a rule (Allowed or
Ask) for this site to use your Windows sign-in." "Always allow" in the approval dialog creates a rule, so the next
navigation already has it (W3).

### W3 – Restart when the list changes

The flag is read only at launch. Before each navigation the adapter compares the effective list with the list it was
launched with; if they differ it waits for running calls (at most the page timeout), closes the browser and launches it
with the new list. The waiting call then navigates in the new browser. Cookies stay in the profile.

### W4 – No delegation

No `--auth-negotiate-delegate-allowlist`. Reading a page does not need the server to act as the user elsewhere.

### W5 – Entra seamless SSO

SharePoint Online and Microsoft 365 with Windows sign-in: the Entra sign-in page asks the browser for a Kerberos ticket
for `autologon.microsoftazuread-sso.com`. With that host in the list, the sign-in runs without user input on a
domain-joined computer in the company network. On an Entra-joined computer Edge can also use the Windows account
directly. Which of the two applies on the owner's laptop and whether either works headless is not known yet – task 4.

### W6 – Headless first, visible-minimised only if needed

Headless stays the default. If the test (task 4) shows that SharePoint Online signs in silently only with a visible
window, the adapter starts the browser visible and minimised (no taskbar flash, window off the work area), as v1
did. Decided after the test, recorded in decision 0012.

### W7 – "Sign in…" stays, now per site

For sites that use their own sign-in (other credentials, external or internal) and as a fallback. It is no longer the
normal way. New: row action "Sign in…" on the Sites page and in the Log opens the window at that site
(`https://<host><path>/` of the rule or the logged URL), so the owner signs in exactly where the Windows sign-in does
not fit. The cookies of that site stay in the one profile; other sites are not affected because each site's
sign-in is its own cookie. Rejected: one profile per site – more disk, more processes, and the manager would need to
route calls to profiles; cookies per site already give the separation needed for reading.

## Risks

- Company Edge policies (`AuthServerAllowlist`) override the launch flag. Mitigation: the Browser page shows the
  effective list and, if Edge reports a policy for it, a hint "Your company sets this list". Test on the owner's laptop.
- Restart costs a few seconds after a rule change. Acceptable; rule changes are rare.
- More hosts get the Windows sign-in than in v2.1 (by design). Bounded by the site rules; blocked and unknown hosts
  never get it.
