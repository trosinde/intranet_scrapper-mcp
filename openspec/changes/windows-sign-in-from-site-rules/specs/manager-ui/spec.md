## MODIFIED Requirements

### Requirement: Sites page
The Sites page SHALL show the default for sites without a rule, "Add rule" (pattern, mode, label), "Test a URL", the
"New sites" list and the rule table (pattern, mode as Allowed / Ask / Blocked switch in green / yellow / red, label,
search, calls 30 days, last call, source) with "Sign in…", edit and delete. Import and export as JSON SHALL be offered.

#### Scenario: Change mode in the table
- **WHEN** the user switches `wiki.example.local` from Allowed to Ask
- **THEN** the change is saved immediately and applies to the next call

### Requirement: Log page
The Log page SHALL show the records with the columns time, client, tool, site and path, result, rule, now; filters as
in `audit-log`; "Set rule" per row and for selected rows; and "Sign in…" for the selected row.

#### Scenario: Live update
- **WHEN** a call finishes while the Log page is open
- **THEN** the row appears at the top without reloading

#### Scenario: Sign in from the log
- **WHEN** the user selects a row with `partner.example.com/reports?…` and clicks "Sign in…"
- **THEN** the sign-in window opens at `https://partner.example.com/reports`

### Requirement: Browser page
The Browser page SHALL show Edge version and status, sign-in state, "Sign in…", "Show browser while working", "Windows
sign-in for" with the warning that its entries replace the Windows intranet zone, sign-in hosts, page timeout, parallel
tabs, idle close and "Clear sign-ins and cookies".

#### Scenario: Status
- **WHEN** the browser is running headless
- **THEN** the page shows "Running · invisible · 2 tabs open"
