## ADDED Requirements

### Requirement: Record write calls
A record of a SharePoint write tool SHALL show the site and folder path. It SHALL NOT hold file names, link URLs or the plan id.

#### Scenario: Delete logged
- **WHEN** a client deletes three files in `azdo-mcp` after approval
- **THEN** the record shows tool `sharepoint_delete`, the folder path of `azdo-mcp`, result `approved`, and no file names
