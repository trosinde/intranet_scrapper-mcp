# mcp-adapter

## ADDED Requirements

### Requirement: stdio adapter
The system SHALL provide `intranet-mcp.exe --stdio` that speaks MCP over stdio using the
official C# SDK and writes nothing but protocol messages to stdout.

#### Scenario: Handshake without manager
- **WHEN** a client sends `initialize` and `tools/list`
- **THEN** the adapter answers both locally, even if the manager is not running

### Requirement: Forwarding to the manager
The adapter SHALL forward every `tools/call` over the named pipe to the manager and return
its result unchanged.

#### Scenario: Manager not running
- **WHEN** a `tools/call` arrives and the pipe does not exist
- **THEN** the adapter starts `IntranetMcp.Manager.exe --background` and waits up to 30 s
- **AND** returns a tool error "Manager not reachable" if the pipe is still missing

#### Scenario: Several sessions
- **WHEN** three clients run adapters at the same time
- **THEN** all calls are served by the one browser in the manager without blocking each other

### Requirement: Pipe restricted to current user
The manager SHALL create the pipe with an ACL that grants access only to the SID of the
current user, and the pipe name SHALL include that SID.

#### Scenario: Other user
- **WHEN** a process of another Windows user tries to open the pipe
- **THEN** the connection is refused
