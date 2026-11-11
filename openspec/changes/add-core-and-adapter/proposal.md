## Why
v1 uses .NET Framework 4.8 and a hand-written MCP implementation; the pipe has no explicit ACL
and credentials go to any host.

## What Changes
- New solution with Core, Server and test projects (net10.0)
- stdio adapter on the official MCP SDK; tools/list served locally
- IPC contract and SID-restricted named pipe
- Host allowlist in Core

## Impact
Specs: mcp-adapter, host-allowlist. Kept from v1: tool names and parameters.
