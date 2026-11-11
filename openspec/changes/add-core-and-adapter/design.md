# Design

## Context

Clean re-implementation of v1 (.NET Framework 4.8, hand-written MCP, pipe without explicit ACL).
Same communication architecture and conventions as AzdoMcp v2. Core must be testable on Linux;
Windows-only code lives in Browser and Manager (change add-browser-tools).

The one structural difference to AzdoMcp: AzDO tools run inside `azdo-mcp.exe` (REST calls), so
its server works without the Manager. IntranetMcp tools need the single Edge browser held by the
Manager, so **every** `tools/call` is forwarded over the pipe. `initialize`, `ping` and
`tools/list` never need the Manager.

## Goals / Non-Goals

**Goals:**
- `intranet-mcp.exe --stdio` as a thin adapter, one process per MCP client session.
- Pipe protocol and naming like AzdoMcp v2 (JSON lines, `hello`, per-user SID pipe, CurrentUserOnly).
- Host allowlist enforced on the Manager side before any browser work.
- All of it testable on Linux with a fake manager.

**Non-Goals:**
- Browser, Manager process, tool execution (→ add-browser-tools).
- Permissions, approvals, call log file (→ add-tool-permissions).
- HTTP/SSE transport. Not part of v2.0; not to be added without asking.

## Decisions

### 1. Client ↔ adapter: MCP over stdio

- Claude Code, OpenCode, Claude Desktop and VS Code start `intranet-mcp.exe --stdio` themselves as
  a child process. No service, no web server, no port.
- Protocol: JSON-RPC 2.0, one message per line over stdin/stdout, via the official SDK
  `ModelContextProtocol` used directly: `McpServer.Create` + `StdioServerTransport`, low-level
  `ListToolsHandler`/`CallToolHandler` (`IntranetMcp.Core/Mcp/IntranetMcpServer.cs`). No generic
  host, no attribute-based tools. Tools come from `ToolCatalog` (Core) with the v1 JSON schemas
  verbatim, so permissions can filter later and the schema stays exactly v1.
  Alternative: attributes on methods (as first written in tasks.md 1.3) – rejected: the schema
  would be generated from C# types (`integer` instead of v1 `number`) and the AzDO convention is
  the catalog.
- stdout carries only MCP messages. `Program.cs` redirects `Console.Out` to stderr before anything
  else runs; the SDK's stdio transport writes to the raw stdout stream. Logging goes to stderr
  (`StderrLoggerProvider`, level via `INTRANETMCP_LOG_LEVEL`, default Warning). Tested by an
  end-to-end test that parses every stdout line as JSON-RPC with logging at Trace.
- Supported by the SDK: `initialize` (2024-11-05, 2025-03-26, 2025-06-18, 2025-11-25 – the version
  the client asks for is returned), `notifications/initialized`, `ping`, `tools/list`,
  `tools/call`, `notifications/cancelled`. `ProtocolVersion` is not pinned: pinning to 2025-11-25
  would force that version on older clients (tested). The SDK additionally offers 2026-07-28
  (`server/discover`, no `ping`) to clients that ask for it – see Open Questions.
- `tools/list` is static (deny tools stay listed, spec tool-permissions), so
  `capabilities.tools.listChanged = false` and no FileSystemWatcher in the adapter.
- Requests run concurrently (SDK); a call waiting on the Manager never blocks others.
- Lifetime: when the client closes stdin, `RunAsync` returns and the process exits with 0.

### 2. Adapter ↔ Manager: named pipe

- Name `IntranetMcp-<SID of current user>` (`PipeNames.ForUser`, SID via `WindowsIdentity` in the
  Server project, `Environment.UserName` on Linux for tests). `INTRANETMCP_PIPE_NAME` overrides it
  for tests; the override must still start with `IntranetMcp-`.
- Created with `PipeOptions.CurrentUserOnly` on both ends: on Windows the server instance gets an
  ACL for the current user only and the client checks the pipe owner; on Unix the peer
  credentials are checked. The first instance uses `FirstPipeInstance`, so a pipe squatted by
  another process makes the Manager start fail instead of sharing the name.
  Decision (review 2026-11-11): `CurrentUserOnly` is sufficient, no additional hand-built ACL.
  `IPipeServerStreamFactory` stays as a test seam. `WindowsPipeTests` (Windows only) check the SID
  in the pipe name and that the pipe ACL allows only the current user.
- Framing: JSON lines (one compact JSON object per line, UTF-8), as in AzdoMcp v2; max line 64 MB
  (capped screenshots/PDFs as base64). Alternative: length-prefixed JSON (first draft of tasks.md
  1.4) – rejected for consistency with AzDO and easier debugging.
- Messages (`IpcMessage`, field `type`):
  | type | direction | content |
  | --- | --- | --- |
  | `hello` | adapter → manager | protocolVersion, clientName (MCP clientInfo.name), pid; must be first |
  | `tool_call` | adapter → manager | id, tool, arguments (as sent by the client) |
  | `tool_cancel` | adapter → manager | id; sent when the client cancels (`notifications/cancelled`) |
  | `tool_result` | manager → adapter | id, result = MCP `CallToolResult`, returned to the client unchanged |
  | `error` | manager → adapter | id or none (connection-level, e.g. wrong version), code, message |
  | `event`, `approval_request`, `approval_response`, `approval_cancel` | | reserved for add-tool-permissions (AzDO names) |
- Lazy: the adapter connects on the first `tools/call` and keeps one connection; several calls
  are in flight at once, matched by id. The Manager serves each connection and each call
  concurrently. A lost connection is re-established on the next call; a call that was in flight is
  not retried (it may already have run) and returns "Manager not reachable: connection lost".
- Manager absent: the adapter starts `IntranetMcp.Manager.exe --background` from its own folder
  once and waits up to 30 s; parallel calls share that one attempt. Still no pipe → tool error
  "Manager not reachable". Executable missing → that error immediately. Unlike AzDO there is no
  "read tools keep working" mode, because no tool can run without the browser. Approval-gated
  tools are therefore fail-closed by construction.
- If the adapter process or connection ends, the Manager cancels that adapter's running calls.

### 3. Host allowlist (Core)

- `HostPattern`: `host`, `host:port`, `*.domain`, `*.domain:port`, IPv4, `[IPv6]:port`.
  Compared in IDN ASCII form, lower case, trailing dot removed. No port = any port (like Edge's
  `--auth-server-allowlist`). `*.domain` matches subdomains only, never `domain` itself;
  `*.com`-style single-label wildcards and wildcards on IPs are rejected.
- `HostAllowlist.Check(url)` accepts only absolute http/https URLs; userinfo does not change the
  host. `ToolCallDispatcher` (Manager side, implements `IIpcToolHandler`) checks every tool with a
  `url` before calling `IToolExecutor`; a blocked call returns "Host not allowed: <host>" and is
  logged with outcome `blocked`.
- Redirect blocking and the Edge flags are implemented with the browser (add-browser-tools,
  task 2.4); Core provides the matcher they use.

### 4. Configuration

- Data root `%LOCALAPPDATA%\IntranetMcpData\` (`IntranetMcpPaths`), outside the Velopack install
  root, so config, Edge profile (login) and downloads survive uninstall and updates (decision
  2026-11-11, same as AzdoMcpData). `data\` in the specs means this folder.
- `data\config.json`, model `IntranetMcpConfig` with `hosts`, `permissions`,
  `limits`; strict parsing (unknown fields, wrong types, unknown tools, invalid patterns →
  `ConfigException`); a missing file gives the safe defaults (empty allowlist, execute_js = ask).
  `config.schema.json` is generated from the model and checked by a test.
- Read by the Manager only in this design; the adapter needs no config. Atomic save via temp file
  + `File.Move(overwrite)`. A named mutex for Manager/other writers follows with the Manager.

## Risks / Trade-offs

- [SDK default also offers 2026-07-28] → only for clients that ask for it; initialize clients get
  the version they request. Decide in review whether to block it.
- [Pipe override env var] → same user only; CurrentUserOnly still applies and the name prefix is
  enforced.

## Open Questions

- Block 2026-07-28 (`server/discover`) to match AzdoMcp's 2024-11-05 … 2025-11-25 exactly?
