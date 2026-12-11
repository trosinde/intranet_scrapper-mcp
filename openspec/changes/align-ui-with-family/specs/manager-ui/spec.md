## ADDED Requirements

### Requirement: Look like the MCP family
The main window SHALL follow the look of AzDO MCP Manager: navigation entries without a product name block above
them, the selected entry with a subtle background and a 3 px accent bar at its left edge; tables without vertical
grid lines, one quiet line between rows, small semibold secondary header text and a light accent tint for the
selected row.

#### Scenario: Selected page
- **WHEN** the user opens the page Log
- **THEN** its navigation entry shows a subtle background and the accent bar, and no other entry does

#### Scenario: Selected log row
- **WHEN** the user selects a row in the log
- **THEN** the row gets a light accent tint and its text stays in the primary text colour

### Requirement: Overview status pill
The Overview SHALL show the overall state as a pill under the title: green "Ready", yellow for an approval waiting,
sign-in needed or paused, red for Edge missing or an error, followed by the detail text.

#### Scenario: Approval waiting
- **WHEN** an approval is waiting
- **THEN** the pill is yellow and names the waiting approval
