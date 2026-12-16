## ADDED Requirements

### Requirement: Approval of write calls
A call of `sharepoint_delete` with `dry_run` false and every call of `sharepoint_upload_link` SHALL show the approval
dialog whenever the group SharePoint write is on, whatever the site mode (a Blocked site still blocks). For a delete
the dialog SHALL show the folder, the number of files and their names; for an upload the folder, the file name and the
link target. The dialog SHALL offer only "Allow once" and "Deny"; no "Always" choice and no "Allow for this session".

#### Scenario: Delete dialog
- **WHEN** a client runs a real delete on `azdo-mcp` with three files in the plan
- **THEN** the dialog names the folder and the three files and offers "Allow once" and "Deny"

#### Scenario: Site Allowed
- **WHEN** the site rule is Allowed
- **THEN** the real delete still asks
