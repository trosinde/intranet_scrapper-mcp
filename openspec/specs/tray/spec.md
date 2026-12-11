# tray Specification

## Purpose
The tray icon and menu of Intranet MCP Manager: status colour, status lines, opening the manager, sign-in, pause and autostart.

## Requirements

### Requirement: Tray icon with status colour
The tray icon SHALL show the product symbol with a status dot: green (ready), yellow (approval waiting, sign-in
needed, paused) and red (Edge not found, manager error). The tooltip SHALL name the state.

#### Scenario: Approval waiting
- **WHEN** an approval is waiting
- **THEN** the dot is yellow and the tooltip reads "Intranet MCP – 1 approval waiting"

### Requirement: Tray menu
Left or right click SHALL open a menu with: status lines (browser, clients, waiting approvals, new sites) each with a
coloured dot, "Open Intranet MCP Manager", "Sign in…", "Pause access" / "Resume access", "Start with Windows" and
"Quit".

#### Scenario: Pause from the tray
- **WHEN** the user clicks "Pause access"
- **THEN** the dot turns yellow, the item reads "Resume access" and calls fail with "Paused by the user"
