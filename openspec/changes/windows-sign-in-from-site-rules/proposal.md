## Why

The owner's expectation, as with v1: the manager uses his Windows sign-in by itself, without a separate sign-in.
That includes SharePoint Online and Microsoft 365, which his company signs in with the Windows account.

v2 does not do that. Edge gets the Windows sign-in (Kerberos/NTLM) only for sites it puts in the Windows intranet zone
and for hosts in "Windows sign-in for", and that list is empty by default. Company hosts with dots in the name are
often not in the intranet zone. They show a sign-in page instead of the content, and the only way out is "Sign in…" in
a separate window. SharePoint Online with Windows sign-in (Entra seamless SSO) also needs Kerberos for
`autologon.microsoftazuread-sso.com`, which is in no list.

v1 sent the Windows sign-in to every host and allowed Kerberos delegation everywhere (analysis of the v1 code,
11 Nov 2026, branch `change/add-core-and-adapter`, `docs/openspec-v2.md`). It worked, but without any limit. The
v2 rebuild limited it to a list and left the list empty, so in practice nothing signs in by itself.

## What Changes

- The Windows sign-in list is built automatically: the hosts of all site rules on **Allowed** or **Ask**, plus the
  Entra sign-in host `autologon.microsoftazuread-sso.com`, plus the hosts in "Windows sign-in for" (now an addition,
  no longer the only source). Hosts of rules on **Blocked** never get the Windows sign-in.
- When the list changes (a rule is added, changed or removed, also from the log, "New sites" or the approval dialog),
  the browser restarts with the new list before the next navigation; running calls finish first.
- No Kerberos delegation (as before in v2; v1 had it, reading pages does not need it).
- The Browser page shows the effective list ("Windows sign-in is sent to") read-only.
- "Sign in…" stays as the fallback for sites that need their own sign-in (external sites, internal services with
  other credentials) and can now be started per site: row action "Sign in…" on the Sites page and in the Log opens the
  window at that site. That sign-in stays in the profile for that site; all other sites keep the Windows sign-in.
- Check on the owner's company laptop: on-prem site and SharePoint Online open headless without any sign-in. If
  SharePoint Online needs a visible window for the silent sign-in, the adapter gets a "visible, minimised" start like
  v1 (task 4.3, decided after the test).

## Capabilities

### New Capabilities

None.

### Modified Capabilities

- `browser-session`: requirements `Windows authentication` and `Sign in`.

## Impact

- Core: new `WindowsSignInList` (pure function of site rules, settings and the built-in Entra host), tests first.
- Browser adapter: launch argument from that list, restart when it changes.
- Manager: Browser page shows the effective list, label of the manual field changes to "Also send Windows sign-in to";
  row action "Sign in…" on the Sites page and in the Log.
- Manual (`manager.md`, `getting-started.md`, `troubleshooting.md`), README, concept, decision 0012, decision 0003
  gets a pointer to 0012.
- Security: the Windows sign-in goes to every host the user allows or asks for, also from sub-resources (images,
  scripts) loaded from such hosts. It never goes to blocked hosts or to hosts without a rule. Same reach as the
  site rules, much less than v1.
