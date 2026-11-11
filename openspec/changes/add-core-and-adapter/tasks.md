## Tasks
- [ ] 1.1 Solution IntranetMcp.Core/.Server/.Core.Tests (net10.0); Directory.Build.props: nullable, warnings as errors
- [ ] 1.2 Config model (config.json in data\) with allowlist, permissions, limits; JSON schema
- [ ] 1.3 Tool definitions for all 7 tools with v1 schemas (attributes, MCP SDK)
- [ ] 1.4 IPC contract (request/response DTOs, length-prefixed JSON), tests on Linux
- [ ] 1.5 Pipe server/client with current-user ACL and SID in pipe name
- [ ] 1.6 Adapter: forward tools/call, start manager if pipe missing, 30 s wait
- [ ] 1.7 HostAllowlist matcher (exact, *.domain, IDN, ports) with tests
- [ ] 1.8 Fake manager for tests: end-to-end adapter test without Windows
