## Context

Reference: AzDO MCP v2.8.0, `openspec/changes/archive/2026-12-12-unify-client-setup/` and
`src/AzdoMcp.Manager.Core/Clients/ClientSetup.cs`. Design artboard: `docs/ui-proposal/ClientsTools.dc.html`.
Where something is unclear, AzDO MCP decides. Own to this server: product name, server name `intranet`, program path,
secrets (sign-in data, real intranet URLs) and the test question.

## Decisions

### D1 Page model in Core

The tests reference Core, not the WPF Manager. The page logic (`ClientsPage` with `Tools`, `ToolCard`, `ClientCard`)
therefore lives in `IntranetMcp.Core/Clients` and reaches clipboard, message boxes and the folder dialog through
`IClientDialogs`. `ClientsViewModel` in the Manager implements the dialogs and adds nothing but the program path.
Core uses `CommunityToolkit.Mvvm`, which the Manager already ships and which has no Windows dependency.

### D2 Tool cards

`ClientsPage.Tools` holds three `ToolCard`s. A `ToolCard` has a `Cli` and a `Desktop` side (`ClientCard`) and
`IsDesktop`; `Active` is the shown side. `Cards` is the flat list of the five configurable sides. OpenCode Desktop is a
`ClientCard` without `Kind` and without prompt (`IsInfoOnly`); its status mirrors the OpenCode side.

### D3 Copilot CLI

Copilot CLI reads user-level servers from `~/.copilot/mcp-config.json`, key `mcpServers`, local entry
`{"type":"local","command":…,"args":[…],"tools":["*"]}`. When `copilot` is not on PATH the side shows "Copilot CLI
(“copilot”) not found on PATH – copy the command or write the file." Writing the file works without the CLI.

### D4 OpenCode format

`OpenCodeFormat` = `V1` (servers directly under `mcp`) or `V2` (under `mcp` → `servers`). Detected from the existing
file: `mcp.servers` is an object → `V2`, else `V1`; no file → `V1`. Writing uses the detected level and never moves
other servers. Detection finds the entry on either level; on both levels the status is "check". A new file is
`opencode.jsonc`; an existing `opencode.json` is used when there is no `opencode.jsonc`.

### D5 OpenCode in WSL

`ToWslPath` turns `C:\Users\…\IntranetMcp.exe` into `/mnt/c/Users/…/IntranetMcp.exe`. The OpenCode side has `IsWsl`;
with WSL the snippet, location and prompt switch, the only action is "Copy JSON" and the status is "copy to set up"
(the Manager cannot see the WSL file). WSL is a variant of the OpenCode side, not a `ClientKind` of its own.

### D6 Folded prompt

Folded by default. "Copy prompt" copies the full prompt in either state.

### D7 Claude Code through its CLI

"Run" starts `claude mcp add --scope user intranet -- "<exe>" --stdio`, as in AzDO MCP. This replaces the part of
decision 0007 that wrote `~/.claude.json` directly. The CLI makes no backup; the requirement "Backup before writing"
covers the files the Manager writes itself. Detection still reads `~/.claude.json`.

### D8 Clients on the Overview

A card "Clients" lists all clients as in AzDO MCP: "active" when a client of that kind is connected, else "set up" or
"not set up". The session knows only the names of connected clients, not the time of their last call; the detail text is
therefore "stdio · connected" instead of "stdio · <time> ago".

## Risks

- Users who relied on "Remove" edit the file by hand or use `claude mcp remove`; the manual says how.
- A client entry of a moved portable folder still shows "set up". The note next to the program path says that the server
  must be added again after moving the folder.
