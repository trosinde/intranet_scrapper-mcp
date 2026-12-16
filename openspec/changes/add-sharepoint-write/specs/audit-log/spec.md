## ADDED Requirements

### Requirement: Record write calls
A record of a SharePoint write tool SHALL also hold the folder (name only), the number of items and whether it was a
dry run. It SHALL NOT hold file names, link URLs or the plan id.

#### Scenario: Delete logged
- **WHEN** a client deletes three files in `azdo-mcp` after approval
- **THEN** the record shows tool `sharepoint_delete`, folder `azdo-mcp`, 3 items, result `approved`
