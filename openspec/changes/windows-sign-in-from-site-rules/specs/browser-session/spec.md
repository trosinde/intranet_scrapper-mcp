## MODIFIED Requirements

### Requirement: Sign in
"Sign in…" (Browser page, tray, toast after `SIGN_IN_NEEDED`, and per site on the Sites page and in the Log) SHALL close
the headless browser, open the same profile visibly at a start URL (the chosen site, else the last site that needed
sign-in, else the user's choice) and wait until the user clicks "Done"; tool calls during this time SHALL wait up to the
page timeout. Cookies SHALL stay in the profile. Per site, the start URL SHALL be `https://` with host, port and path of
the rule, or the logged address without its query string; it SHALL NOT be offered for wildcard rules, for rules on
Blocked and for built-in blocked addresses.

#### Scenario: Sign in to SharePoint Online
- **WHEN** a call failed with `SIGN_IN_NEEDED`, the user clicks "Sign in…", signs in with MFA and clicks "Done"
- **THEN** the next call to that site succeeds headless

#### Scenario: Site with its own sign-in from the Sites page
- **WHEN** `partner.example.com` has a rule on Allowed and needs its own user name and password, and the user clicks
  "Sign in…" in its row, signs in and clicks "Done"
- **THEN** the window opened at `https://partner.example.com/` and the next call to that site succeeds headless

#### Scenario: Wildcard rule
- **WHEN** the rule is `*.example.local`
- **THEN** "Sign in…" in its row is disabled

### Requirement: Windows authentication
Integrated Windows authentication SHALL work without user input for sites Edge treats as intranet zone. The setting
"Windows sign-in for" SHALL be empty by default and take host patterns that are passed to Edge as
`--auth-server-allowlist`; the manager SHALL NOT add hosts to it. Because a non-empty list replaces the intranet zone, the
Browser page SHALL say so. Kerberos delegation SHALL NOT be allowed. If a site asks for the Windows sign-in and Edge does
not send it, the call SHALL fail with `SIGN_IN_NEEDED` and name the setting. Edge SHALL run without HTTP/2, because servers
accept Kerberos and NTLM only over HTTP/1.1.

#### Scenario: On-prem wiki
- **WHEN** `wiki.example.local` uses Kerberos and is in the intranet zone
- **THEN** `intranet_read_page` succeeds without a sign-in window

#### Scenario: Server offers HTTP/2
- **WHEN** the server of `wiki.example.local` offers HTTP/2, asks for Kerberos and is called several times in a row
- **THEN** every call succeeds

#### Scenario: SharePoint Online with the Windows account
- **WHEN** the company signs in to Microsoft 365 with the Windows account and the profile has no cookies
- **THEN** `intranet_read_page` for `contoso.sharepoint.com` succeeds without a sign-in window

#### Scenario: Site outside the intranet zone
- **WHEN** `wiki.example.local` uses Kerberos, is not in the intranet zone and "Windows sign-in for" is empty
- **THEN** the call fails with `SIGN_IN_NEEDED` and the message names "Windows sign-in for" on the page Browser

#### Scenario: List replaces the zone
- **WHEN** "Windows sign-in for" contains only `jira.example.local` and a call goes to `wiki.example.local`, which is in
  the intranet zone
- **THEN** the call fails with `SIGN_IN_NEEDED`
