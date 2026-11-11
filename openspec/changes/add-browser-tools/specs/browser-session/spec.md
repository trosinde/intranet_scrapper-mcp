# browser-session

## ADDED Requirements

### Requirement: Single Edge instance with own profile
The manager SHALL run exactly one Playwright persistent context on channel `msedge` with the
profile in data\edge-profile\, visible window (required for Windows auth), separate from the
user's normal Edge profile.

#### Scenario: Edge not installed
- **WHEN** no Edge installation is found
- **THEN** the manager shows "Microsoft Edge nicht gefunden" and the tray turns red
- **AND** no download or install of a browser is attempted

### Requirement: Start timeout and recovery
The browser start SHALL time out after 90 s; orphaned Edge processes that hold this profile
and stale lock files SHALL be removed before a start.

#### Scenario: Orphaned process
- **WHEN** the manager starts and an Edge process with `--user-data-dir=<our profile>` exists
- **THEN** that process is ended and no other Edge process is touched

### Requirement: First login
The manager SHALL offer "Anmelden" which opens a start URL in the profile so the user can
pass an interactive login (MFA) once; cookies stay in the profile.

#### Scenario: Login persists
- **WHEN** the user completes an interactive login via "Anmelden" and the manager restarts later
- **THEN** tool calls to that site use the stored cookies without a new login prompt
