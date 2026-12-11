## Why

Intranet MCP Manager works, but it looks like plain WPF next to its siblings: the selected page in the navigation
is a strong blue block, tables have grid lines and a bright blue selected row, the overview shows its state as a
dot with text instead of a status pill, and the README has no pictures. AzDO MCP Manager, the family reference, uses
a subtle selected entry with an accent bar, calm table rows, status pills and README images. No design review was
done before the first release.

## What Changes

- Navigation like AzDO MCP: no product name block above the entries (the window title carries it), selected entry
  with a subtle background and a 3 px accent bar on the left, hover subtle.
- Tables (Sites, Log): no vertical grid lines, one quiet line between rows, header in small semibold secondary text,
  selected row in a light accent tint that keeps the text readable, row height 40.
- Overview: state as a pill (green / yellow / red with dot) under the title, like "MCP server running" in AzDO MCP.
- README: overview picture at the top and pictures of Sites, Log and the approval dialog, taken from the manual
  screenshots.
- Screenshots: re-rendered by `screenshots.yml`; the footer shows the newest released version.

## Capabilities

### New Capabilities
- none

### Modified Capabilities
- `manager-ui`: look of navigation, tables and overview status.
- `packaging`: README pictures.

## Impact

- XAML in `src/IntranetMcp.Manager` (Shell, Overview); README; screenshots in `docs/manual/images`.
- No behaviour change, no new package.

## Out of scope

- Dark-mode specific colours beyond the Fluent theme resources.
- New pages or features.
