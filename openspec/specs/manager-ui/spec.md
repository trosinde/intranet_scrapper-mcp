# manager-ui Specification

## Purpose
The main window of Intranet MCP Manager with the pages Overview, Sites, Log, Browser, Tools, MCP clients and Settings.

## Requirements

### Requirement: Main window and navigation
The main window SHALL have the pages Overview, Sites, Log, Browser, Tools, MCP clients and Settings, a footer
"User installation · no admin" and the version. Closing the window SHALL hide it to the tray. All texts SHALL be
English.

#### Scenario: Close
- **WHEN** the user closes the main window
- **THEN** the manager keeps running in the tray

### Requirement: Overview
The Overview SHALL show browser status, active clients, calls today, waiting approvals, blocked calls today, the most
used sites with their mode, the number of new sites, and "Pause access".

#### Scenario: New sites hint
- **WHEN** three sites have no rule
- **THEN** the Overview shows "3 new sites – decide" linking to the Sites page

### Requirement: Sites page
The Sites page SHALL show the default for sites without a rule, "Add rule" (pattern, mode, label), "Test a URL", the
"New sites" list and the rule table (pattern, mode as Allowed / Ask / Blocked switch in green / yellow / red, label,
search, calls 30 days, last call, source) with edit and delete. Import and export as JSON SHALL be offered.

#### Scenario: Change mode in the table
- **WHEN** the user switches `wiki.example.local` from Allowed to Ask
- **THEN** the change is saved immediately and applies to the next call

### Requirement: Log page
The Log page SHALL show the records with the columns time, client, tool, site and path, result, rule, now; filters as
in `audit-log`; and "Set rule" per row and for selected rows.

#### Scenario: Live update
- **WHEN** a call finishes while the Log page is open
- **THEN** the row appears at the top without reloading

### Requirement: Browser page
The Browser page SHALL show Edge version and status, sign-in state, "Sign in…", "Show browser while working", "Windows
sign-in for", sign-in hosts, page timeout, parallel tabs, idle close and "Clear sign-ins and cookies".

#### Scenario: Status
- **WHEN** the browser is running headless
- **THEN** the page shows "Running · invisible · 2 tabs open"

### Requirement: Tools page
The Tools page SHALL list the groups and tools with Allowed / Ask / Blocked, the approval timeout and the session
exceptions with "Revoke".

#### Scenario: Revoke session exception
- **WHEN** the user revokes "Allowed for this session: jira.example.local"
- **THEN** the next call to that site follows its rule again
