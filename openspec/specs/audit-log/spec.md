# audit-log Specification

## Purpose
The log of tool calls: one record per call without page content, retention, the mode a URL would get now, deciding from a row, filters, export and the list of new sites.

## Requirements

### Requirement: One record per call
Every tool call SHALL be logged with time, client, tool, site (host), path, result (`ok`, `approved`, `denied`,
`timeout`, `blocked`, `paused`, `error`), deciding rule or "default", duration and size of the returned content.
Pending approvals SHALL appear as "waiting for approval". The log SHALL NOT contain page or document content, search
terms, cookies or tokens; query strings and fragments SHALL be replaced by `?…` unless "Keep query strings" is on.

#### Scenario: Read page logged
- **WHEN** Claude Code reads `https://wiki.example.local/display/LAB/Home?token=abc`
- **THEN** the record shows client "Claude Code", tool `intranet_read_page`, site `wiki.example.local`, path `/display/LAB/Home?…`, result `ok`

### Requirement: Retention
Records SHALL be kept 30 days (setting 1–365) in `audit.db` and deleted afterwards; "Clear log" SHALL delete all
records after confirmation.

#### Scenario: Old records
- **WHEN** a record is 31 days old and retention is 30 days
- **THEN** it is deleted at the next start or within 24 hours

### Requirement: Mode now
Each row SHALL show, next to the result at the time, the mode the URL would get now with the current rules.

#### Scenario: Rule added later
- **WHEN** a row shows result `approved` and the user then blocks the site
- **THEN** the row's "Now" column shows Blocked

### Requirement: Decide from a row
Each row SHALL offer "Set rule" with mode Allowed / Ask / Blocked and the scopes page, each parent path, site and parent
domain (never a public suffix). Saving SHALL create or update the rule with source "log". Several selected rows SHALL
be decided at once at site scope.

#### Scenario: Block a path from the log
- **WHEN** the user opens "Set rule" on a row for `wiki.example.local/display/HR/Salaries`, picks scope `wiki.example.local/display/HR` and Blocked
- **THEN** the rule exists on the Sites page with source "log" and the row's "Now" shows Blocked

### Requirement: Filters and export
The log SHALL filter by period, client, site, result and "without rule", search in site and path, and export the
filtered rows as CSV.

#### Scenario: Only without rule
- **WHEN** the filter "without rule" is on
- **THEN** only rows decided by the default are shown

### Requirement: New sites
Sites that were decided only by the default SHALL be listed on the Sites page under "New sites" with number of calls,
last call and one-click Allow / Ask / Block (site scope) and "Dismiss". A site leaves the list when a rule matches it.

#### Scenario: New site decided
- **WHEN** `jira.example.local` was asked twice and the user clicks "Allow" in "New sites"
- **THEN** the rule `jira.example.local` Allowed exists and the site disappears from "New sites"
