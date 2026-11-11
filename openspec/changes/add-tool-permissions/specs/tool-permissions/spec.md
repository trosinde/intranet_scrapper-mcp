# tool-permissions

## ADDED Requirements

### Requirement: Permission level per tool
Each tool SHALL have one level: allow, ask or deny. Defaults: all read tools allow,
`intranet_download_pdf` allow, `intranet_execute_js` ask.

#### Scenario: Denied tool
- **WHEN** a tool with level deny is called
- **THEN** it returns "Tool disabled in IntranetMcp Manager" without touching the browser
- **AND** the tool stays in tools/list so the AI can explain why it fails

### Requirement: Approval for level ask
For level ask the manager SHALL show a toast with tool, host and the first 300 characters of
the script, with "Zulassen", "Immer für diesen Host" and "Ablehnen".

#### Scenario: No answer
- **WHEN** the user does not answer within 60 s
- **THEN** the call is rejected with "Not approved by user"

#### Scenario: Always for host
- **WHEN** the user picks "Immer für diesen Host"
- **THEN** later calls of this tool on this host run without asking until revoked in the manager

### Requirement: execute_js
`intranet_execute_js(url, script, preWaitMs = 0, timeoutMs = 60000)` SHALL run the script after
rendering and return its JSON-serialized result (max 200 000 characters).

#### Scenario: Script returns a value
- **WHEN** an approved call runs a script that returns `{ "count": 3 }`
- **THEN** the tool returns the JSON `{"count":3}`

### Requirement: Call log
Every tool call SHALL be logged with time, client, tool, host, level, outcome and duration;
URLs are logged without query string, scripts as SHA-256 hash.

#### Scenario: Logged call
- **WHEN** `intranet_execute_js` is called with `https://wiki.corp/page?id=7`
- **THEN** the log entry contains `https://wiki.corp/page` and the script's SHA-256 hash, not the query string or script text
