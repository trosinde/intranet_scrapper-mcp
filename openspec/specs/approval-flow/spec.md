# approval-flow Specification

## Purpose
How the user answers calls whose mode is Ask: approval dialog and toast, scopes to remember, coalescing per site, timeout and pausing all access.

## Requirements

### Requirement: Approval dialog
For a call whose effective mode is Ask, the manager SHALL show a dialog with: the client name, the tool, the URL with
the host emphasised, the redirect source if the hop came from a redirect, and the reason (deciding rule or default).
It SHALL offer "Allow once", "Deny", "Allow for this session" and a "Remember" choice of scope (this page, each parent
path, site, parent domain) with "Always allow" and "Always block". The call SHALL wait for the answer before any
request is sent to the site.

#### Scenario: Allow once
- **WHEN** the user clicks "Allow once"
- **THEN** the call runs, no rule is saved and the log shows result "approved"

#### Scenario: Always allow the site
- **WHEN** the user chooses scope "wiki.example.local" and clicks "Always allow"
- **THEN** the rule `wiki.example.local` Allowed is saved with source "dialog" and the call runs

#### Scenario: Always block the path
- **WHEN** the user chooses scope "wiki.example.local/display/HR" and clicks "Always block"
- **THEN** the rule is saved as Blocked and the call fails with "Denied by the user"

### Requirement: Toast when the window is not in front
If the manager window is not the foreground window, a Windows toast with "Allow once", "Deny" and "Open" SHALL appear
together with the dialog; answering either closes both.

#### Scenario: Answer from the toast
- **WHEN** the user clicks "Deny" in the toast
- **THEN** the dialog closes and the call fails with "Denied by the user"

### Requirement: Coalescing
Waiting calls for the same site SHALL share one dialog showing their count. An answer with a remembered scope SHALL
settle every waiting call the scope covers; "Allow once" and "Deny" SHALL settle all calls shown in the dialog.

#### Scenario: Three pages of one site
- **WHEN** a client requests three pages of `wiki.example.local` within a second and the user clicks "Allow once"
- **THEN** one dialog showed "3 pages" and all three calls run

### Requirement: Timeout
A request without an answer SHALL be denied after the approval timeout (default 120 s, range 10–3600 s). The dialog
SHALL show the remaining time.

#### Scenario: No answer
- **WHEN** the timeout passes
- **THEN** the call fails with "No answer – denied", the dialog and toast close and the log shows "timeout"

### Requirement: Pause
The tray and the Overview SHALL offer "Pause access": while paused every tool call SHALL fail with "Paused by the
user" without opening a page, until the user resumes.

#### Scenario: Paused
- **WHEN** access is paused and a client calls `intranet_read_page`
- **THEN** the call fails with "Paused by the user" and is logged as "paused"
