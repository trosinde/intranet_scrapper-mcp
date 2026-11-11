# host-allowlist

## ADDED Requirements

### Requirement: Allowlisted hosts only
The system SHALL fetch pages and send Windows credentials only for hosts that match the
allowlist in config.json (exact host or `*.domain` pattern). The default list is empty.

#### Scenario: Host not listed
- **WHEN** a tool is called with `https://example.org/page`
- **THEN** no navigation happens and the tool returns "Host not allowed: example.org"
- **AND** the call is logged with outcome "blocked"

#### Scenario: Redirect to an unlisted host
- **WHEN** an allowed page redirects to an unlisted host
- **THEN** the navigation is aborted before the request leaves the machine

### Requirement: Edge authentication flags from allowlist
The browser SHALL be started with `--auth-server-allowlist` set to the allowlist and SHALL NOT
set `--auth-negotiate-delegate-allowlist` unless delegation is enabled per host.

#### Scenario: Allowlist changed
- **WHEN** the user saves a new allowlist in the manager
- **THEN** the browser restarts with the new flags after running calls finish
