# browser-session Specification

## Purpose
The installed Microsoft Edge with its own persistent profile: invisible by default, sign-in on demand, Windows authentication, tab and time limits, clearing browser data.

## Requirements

### Requirement: Installed Edge with its own profile
The manager SHALL drive the installed Microsoft Edge (Playwright channel `msedge`) with one persistent profile in
`%LOCALAPPDATA%\IntranetMcpData\browser-profile`, separate from the user's own Edge profile. It SHALL NOT download a
browser. Without Edge the status SHALL be "Microsoft Edge not found" and tools SHALL fail with `BROWSER_UNAVAILABLE`.

#### Scenario: Edge missing
- **WHEN** Edge is not installed
- **THEN** the Browser page shows "Microsoft Edge not found", the tray is red and `ping` reports the browser as unavailable

### Requirement: Invisible by default
The browser SHALL run headless by default and start on the first tool call; it SHALL close after 10 minutes without a
call (setting 1–120 min). The setting "Show browser while working" SHALL run it visibly for troubleshooting.

#### Scenario: First call starts the browser
- **WHEN** the manager has just started and a client calls `intranet_read_page`
- **THEN** the browser starts headless and the call succeeds without a visible window

### Requirement: Sign in
"Sign in…" (Browser page, tray, toast after `SIGN_IN_NEEDED`) SHALL close the headless browser, open the same profile
visibly at a start URL (last site that needed sign-in, else the user's choice) and wait until the user clicks "Done";
tool calls during this time SHALL wait up to the page timeout. Cookies SHALL stay in the profile.

#### Scenario: Sign in to SharePoint Online
- **WHEN** a call failed with `SIGN_IN_NEEDED`, the user clicks "Sign in…", signs in with MFA and clicks "Done"
- **THEN** the next call to that site succeeds headless

### Requirement: Windows authentication
Integrated Windows authentication SHALL work for sites Edge treats as intranet zone. The setting "Windows sign-in for"
SHALL take host patterns that are passed to Edge as `--auth-server-allowlist`.

#### Scenario: On-prem wiki
- **WHEN** `wiki.example.local` uses Kerberos and is in the intranet zone
- **THEN** `intranet_read_page` succeeds without a sign-in window

### Requirement: Limits
Every call SHALL use a new tab that is closed afterwards. At most 4 tabs (setting 1–8) SHALL load at once; further
calls wait. Page load SHALL time out after 30 s (setting 5–120 s) with `PAGE_TIMEOUT`.

#### Scenario: Slow page
- **WHEN** a page does not finish loading within 30 s
- **THEN** the call fails with `PAGE_TIMEOUT` and the tab is closed

### Requirement: Clear browser data
The Browser page SHALL offer "Clear sign-ins and cookies", which deletes the profile after confirmation; the next call
starts with an empty profile.

#### Scenario: Clear
- **WHEN** the user confirms "Clear sign-ins and cookies"
- **THEN** `browser-profile` is deleted and the status says "Not signed in"
