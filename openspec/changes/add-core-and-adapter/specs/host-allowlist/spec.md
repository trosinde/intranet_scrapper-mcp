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

### Requirement: Allowlist pattern syntax
Patterns SHALL be `host`, `host:port`, `*.domain` or `*.domain:port` (IPv6 in brackets). Hosts SHALL
be compared case-insensitively in IDN ASCII form without trailing dot. A pattern without port SHALL
match every port. `*.domain` SHALL match subdomains only, not `domain` itself. Only absolute http and
https URLs SHALL pass. Invalid patterns (scheme, path, `*`, `*.com`, wildcard on an IP) SHALL make
the configuration invalid.

#### Scenario: Wildcard and apex
- **WHEN** the allowlist contains `*.corp.example`
- **THEN** `https://wiki.corp.example/` is allowed and `https://corp.example/` is not

#### Scenario: IDN host
- **WHEN** the allowlist contains `bücher.example`
- **THEN** `https://xn--bcher-kva.example/` is allowed

#### Scenario: Port in pattern
- **WHEN** the allowlist contains `intranet.corp:8443`
- **THEN** `https://intranet.corp:8443/` is allowed and `https://intranet.corp/` is not

#### Scenario: Non-http URL
- **WHEN** a tool is called with `file:///C:/Windows/win.ini`
- **THEN** no navigation happens and the tool returns "Unsupported URL scheme: file"

### Requirement: Edge authentication flags from allowlist
The browser SHALL be started with `--auth-server-allowlist` set to the allowlist and SHALL NOT
set `--auth-negotiate-delegate-allowlist` unless delegation is enabled per host.

#### Scenario: Allowlist changed
- **WHEN** the user saves a new allowlist in the manager
- **THEN** the browser restarts with the new flags after running calls finish
