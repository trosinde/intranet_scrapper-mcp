## ADDED Requirements

### Requirement: Updates
The installed Manager SHALL check the GitHub releases of `trosinde/intranet_scrapper-mcp` silently at start and every
six hours while it runs and SHALL show the result in the footer. It SHALL install an update only after the user
confirms; before the swap it SHALL close Edge, and it SHALL restart in the tray. The portable zip and development
builds SHALL NOT check.

#### Scenario: Update available
- **WHEN** a newer release exists
- **THEN** the footer shows "Update available (<version>)" and **Install update**

#### Scenario: User declines
- **WHEN** the user clicks **Install update** and answers No
- **THEN** nothing is downloaded and the footer still shows the update

#### Scenario: Portable copy
- **WHEN** the Manager runs from the portable zip
- **THEN** it never checks and the footer shows "Updates: portable version"

### Requirement: Update channel
A prerelease installation (version with `-`) SHALL also consider prereleases; a regular installation SHALL NOT.

#### Scenario: Regular installation
- **WHEN** 0.2.0 is installed and 0.3.0-rc.1 is released
- **THEN** the footer shows "Updates: up to date"

#### Scenario: Release candidate follows release candidates
- **WHEN** 0.3.0-rc.1 is installed and 0.3.0-rc.2 is released
- **THEN** 0.3.0-rc.2 is offered
