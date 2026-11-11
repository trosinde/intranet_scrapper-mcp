# windows-packaging

## ADDED Requirements

### Requirement: Per-user installer
The build SHALL produce a Velopack `Setup.exe` that installs into %LOCALAPPDATA%\IntranetMcp
without admin rights, adds a Start menu entry and an HKCU uninstall entry.

#### Scenario: Install as standard user
- **WHEN** a standard user without admin rights runs `Setup.exe`
- **THEN** the app is installed into %LOCALAPPDATA%\IntranetMcp without a UAC prompt

### Requirement: Updates
The manager SHALL check for updates on start and install them only after the user confirms,
warning that running adapters lose their connection once.

#### Scenario: Update available
- **WHEN** the manager starts and a newer version is available
- **THEN** it asks the user, names the adapter disconnect, and installs only after confirmation

### Requirement: Portable ZIP
The build SHALL also ship the Velopack Portable.zip from the same `vpk pack` run; it runs from any folder; in portable mode data lives
next to the exe, the update check is off and users fetch new versions manually
(intended for locked-down or test machines).

#### Scenario: Portable start
- **WHEN** the portable build is started from an arbitrary folder
- **THEN** data is stored next to the exe and no update check runs

### Requirement: Migration from v1
On first start the manager SHALL detect %APPDATA%\McpIntranetScraper and offer to remove it,
including its HKCU-Run entry; the old Edge profile is not copied.

#### Scenario: v1 present
- **WHEN** the manager starts for the first time and %APPDATA%\McpIntranetScraper exists
- **THEN** it offers to remove the folder and its HKCU-Run entry and does not copy the old Edge profile
