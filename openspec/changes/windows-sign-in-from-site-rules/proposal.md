## Why

The owner's expectation, as with v1: the manager uses the Windows sign-in by itself, without a separate sign-in. The
first version of this change wanted to build Edge's sign-in list (`--auth-server-allowlist`) from the site rules. The
spike on the owner's company laptop (12 Dec 2026, results in `design.md`) showed that this is not needed and would do
harm:

- v2.1 already signs in by itself, headless and with an empty profile, to the on-prem site and to SharePoint Online.
- The list does not add to the Windows intranet zone, it **replaces** it. A list built from the rules would take the
  Windows sign-in away from every intranet site without a rule, where it works today.

What is really missing is smaller:

- If Edge holds the Windows sign-in back, the call fails with `NAVIGATION_FAILED … ERR_INVALID_AUTH_CREDENTIALS`, which
  tells nobody what to do.
- "Windows sign-in for" does not say that an entry there switches the intranet zone off.
- "Sign in…" for a site with its own user name and password needs the address typed on the Browser page.
- On-prem sites with Kerberos on IIS often fail with `ERR_UNEXPECTED`, because Edge sends the ticket over HTTP/2.

## What Changes

- The Windows intranet zone stays the normal case; the manager builds no list. "Windows sign-in for" stays, empty by
  default, and the Browser page warns that it replaces the zone.
- A call to a site that asks for the Windows sign-in and does not get it fails with `SIGN_IN_NEEDED` and names the
  setting to check.
- "Sign in…" can be started per site: in the row of a rule on the Sites page and for the selected row in the Log.
- Edge runs without HTTP/2, so the Windows sign-in works every time.
- The manual no longer says that SharePoint Online always needs one visible sign-in.

Dropped from the first version: list from the site rules, Entra host in the list, restart when the list changes, visible
minimised start.

The change keeps its name, so that the pull request and the branch stay the same.

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `browser-session`: requirements `Windows authentication` and `Sign in`.
- `manager-ui`: requirements `Sites page`, `Log page` and `Browser page`.

## Impact

- Core: `SignInStart` (start URL of a rule or a log row), `BrowserErrors.WindowsSignInNotSent`.
- Browser adapter: `ERR_INVALID_AUTH_CREDENTIALS` becomes `SIGN_IN_NEEDED`.
- Manager: "Sign in…" on the Sites page and in the Log, texts on the Browser page.
- Manual, README, concept, decision 0012 with a pointer in 0003.
- Security: no site gets the Windows sign-in that does not get it in v2.1.
