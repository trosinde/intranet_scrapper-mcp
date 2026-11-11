# mcp-adapter

## ADDED Requirements

### Requirement: stdio adapter
The system SHALL provide `intranet-mcp.exe --stdio` that speaks MCP over stdio using the
official C# SDK and writes nothing but protocol messages to stdout.

#### Scenario: Handshake without manager
- **WHEN** a client sends `initialize` and `tools/list`
- **THEN** the adapter answers both locally, even if the manager is not running

#### Scenario: Only protocol messages on stdout
- **WHEN** the adapter runs with the most verbose log level and handles initialize, ping, tools/list and tools/call
- **THEN** every line on stdout is a JSON-RPC 2.0 message and all diagnostics go to stderr

#### Scenario: Protocol versions
- **WHEN** a client sends `initialize` with protocol version 2024-11-05, 2025-03-26, 2025-06-18 or 2025-11-25
- **THEN** the adapter answers with that version and supports `ping`, `tools/list` and `tools/call`

#### Scenario: Client closes stdin
- **WHEN** the client closes stdin
- **THEN** the adapter process exits with code 0

### Requirement: Forwarding to the manager
The adapter SHALL forward every `tools/call` over the named pipe to the manager and return
its result unchanged.

#### Scenario: Manager not running
- **WHEN** a `tools/call` arrives and the pipe does not exist
- **THEN** the adapter starts `IntranetMcp.Manager.exe --background` and waits up to 30 s
- **AND** returns a tool error "Manager not reachable" if the pipe is still missing

#### Scenario: Parallel calls in one session
- **WHEN** a client sends three `tools/call` without waiting for the answers
- **THEN** the adapter forwards them over one pipe connection and the manager runs them concurrently

#### Scenario: Client cancels a call
- **WHEN** the client sends `notifications/cancelled` for a running `tools/call`
- **THEN** the adapter sends `tool_cancel` and the manager cancels that call

#### Scenario: Several sessions
- **WHEN** three clients run adapters at the same time
- **THEN** all calls are served by the one browser in the manager without blocking each other

### Requirement: Pipe protocol
Adapter and manager SHALL exchange JSON lines over the pipe, as in AzdoMcp v2: the adapter connects
lazily on the first `tools/call`, sends `hello` (IPC protocol version, client name, PID) first, then
`tool_call`/`tool_cancel` messages with an id; the manager answers each with `tool_result` or `error`.

#### Scenario: Connection without hello
- **WHEN** a process connects to the pipe and sends a `tool_call` before `hello`
- **THEN** the manager answers with an error and closes the connection without running the tool

#### Scenario: Unsupported IPC version
- **WHEN** `hello` carries an IPC protocol version the manager does not support
- **THEN** the manager answers with error `unsupported_version` and runs no tool

### Requirement: Pipe restricted to current user
The manager SHALL create the pipe with an ACL that grants access only to the SID of the
current user, and the pipe name SHALL include that SID.

#### Scenario: Other user
- **WHEN** a process of another Windows user tries to open the pipe
- **THEN** the connection is refused

#### Scenario: Pipe name already taken
- **WHEN** the manager starts and a pipe with its name already exists
- **THEN** the manager does not share the name and the pipe server start fails
