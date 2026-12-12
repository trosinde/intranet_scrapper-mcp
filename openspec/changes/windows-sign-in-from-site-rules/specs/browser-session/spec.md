## MODIFIED Requirements

### Requirement: Sign in
"Sign in…" (Browser page, tray, toast after `SIGN_IN_NEEDED`, and per site: row action "Sign in…" on the Sites page
and in the Log) SHALL close the headless browser, open the same profile
visibly at a start URL (the chosen site; else the last site that needed sign-in, else the user's choice) and wait until the user clicks "Done";
tool calls during this time SHALL wait up to the page timeout. Cookies SHALL stay in the profile. It SHALL be the
fallback for sites that need their own sign-in (other credentials, external or internal); sites that accept the
Windows sign-in SHALL NOT need it. The sign-in of such a site SHALL stay in the profile per site and SHALL NOT replace
the Windows sign-in of other sites.

#### Scenario: Sign in to SharePoint Online
- **WHEN** the company does not sign in to Microsoft 365 with the Windows account, a call failed with
  `SIGN_IN_NEEDED`, the user clicks "Sign in…", signs in with MFA and clicks "Done"
- **THEN** the next call to that site succeeds headless

#### Scenario: Site with its own sign-in
- **WHEN** a call to a site with its own sign-in (not Windows, not Entra) failed with `SIGN_IN_NEEDED`, the user clicks
  "Sign in…", signs in and clicks "Done"
- **THEN** the next call to that site succeeds headless

#### Scenario: Dedicated sign-in from the Sites page
- **WHEN** `partner.example.com` has a rule on Allowed and needs its own user name and password, and the user clicks
  "Sign in…" in its row on the Sites page, signs in and clicks "Done"
- **THEN** the window opened at `https://partner.example.com/`, the next call to that site succeeds headless, and calls
  to `wiki.example.local` still use the Windows sign-in

### Requirement: Windows authentication
The browser SHALL send the user's Windows sign-in (Kerberos/NTLM) without any user input to: the hosts of all site rules
on Allowed or Ask, the Entra sign-in host `autologon.microsoftazuread-sso.com`, the hosts in the setting "Also send
Windows sign-in to", and sites Edge treats as intranet zone. It SHALL NOT send it to hosts of rules on Blocked or to
built-in blocked hosts, and SHALL NOT allow Kerberos delegation. The list SHALL be passed to Edge as
`--auth-server-allowlist`; when it changes, the browser SHALL restart with the new list before the next navigation,
after running calls finished. The Browser page SHALL show the effective list.

#### Scenario: On-prem wiki
- **WHEN** `wiki.example.local` uses Kerberos and is in the intranet zone
- **THEN** `intranet_read_page` succeeds without a sign-in window

#### Scenario: On-prem wiki with a rule
- **WHEN** `wiki.example.local` uses Kerberos, is not in the intranet zone and has a rule on Allowed
- **THEN** `intranet_read_page` succeeds without a sign-in window

#### Scenario: SharePoint Online with Windows sign-in
- **WHEN** `contoso.sharepoint.com/sites/Lab` has a rule on Allowed, the company signs in to Microsoft 365 with the
  Windows account and the profile has no cookies
- **THEN** `intranet_read_page` succeeds without a sign-in window

#### Scenario: Rule added in the approval dialog
- **WHEN** a call to `jira.example.local` waits for approval and the user clicks "Always allow"
- **THEN** the browser restarts with `jira.example.local` in the list and the call succeeds with the Windows sign-in

#### Scenario: Blocked host
- **WHEN** `hr.example.local` has a rule on Blocked
- **THEN** it is not in the list, even if "Also send Windows sign-in to" contains `*.example.local`
