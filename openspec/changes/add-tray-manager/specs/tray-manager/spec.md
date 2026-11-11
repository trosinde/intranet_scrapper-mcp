# tray-manager

## ADDED Requirements

### Requirement: Tray icon
The manager SHALL show a tray icon with status green (ready), yellow (starting or waiting for
approval) and red (error), and a menu: Status, Fenster öffnen, Anmelden, Browser neu starten,
Protokoll, Mit Windows starten, Beenden.

#### Scenario: Close window
- **WHEN** the user closes the main window
- **THEN** the manager minimizes to the tray and keeps serving calls

### Requirement: Single instance
A second manager start SHALL bring the existing window to the front and exit.

#### Scenario: Second start
- **WHEN** the manager is running and the user starts it again
- **THEN** the existing window comes to the front and the second process exits

### Requirement: Windows
The manager SHALL provide the windows Übersicht, Hosts, Tools & Rechte, MCP-Clients and
Protokoll, styled like AzdoMcp Manager (Windows 11, WPF).

#### Scenario: Navigate windows
- **WHEN** the user opens the main window
- **THEN** the navigation offers Übersicht, Hosts, Tools & Rechte, MCP-Clients and Protokoll

### Requirement: Client setup
The window MCP-Clients SHALL show ready-to-copy config snippets for Claude Code, Claude Desktop,
OpenCode (incl. WSL path /mnt/c/...) and VS Code, using the installed exe path.

#### Scenario: Write Claude Desktop config
- **WHEN** the user clicks "Eintragen" for Claude Desktop
- **THEN** the entry is merged into the user's config file, a backup is written first
