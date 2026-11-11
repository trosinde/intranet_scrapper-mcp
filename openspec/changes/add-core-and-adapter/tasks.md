## Tasks
- [x] 1.1 Solution IntranetMcp.Core/.Server/.Core.Tests (net10.0); Directory.Build.props: nullable, warnings as errors
- [x] 1.2 Config model (config.json in data\) with allowlist, permissions, limits; JSON schema
- [x] 1.3 Tool definitions for all 7 tools with v1 schemas (ToolCatalog + low-level MCP SDK handlers, as AzdoMcp v2)
- [x] 1.4 IPC contract (hello, tool_call, tool_cancel, tool_result, error as JSON lines, as AzdoMcp v2), tests on Linux
- [ ] 1.5 Pipe server/client with current-user ACL and SID in pipe name
  (Linux tests green; open until WindowsPipeTests ran green on Windows: SID in name, ACL current user only)
- [x] 1.6 Adapter: forward tools/call, start manager if pipe missing, 30 s wait
- [x] 1.7 HostAllowlist matcher (exact, *.domain, IDN, ports) with tests
- [x] 1.8 Fake manager for tests: end-to-end adapter test without Windows
