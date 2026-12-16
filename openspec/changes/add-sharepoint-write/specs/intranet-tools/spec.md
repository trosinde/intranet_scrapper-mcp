## MODIFIED Requirements

### Requirement: Tool catalogue
The server SHALL offer exactly these tools: `intranet_read_page`, `intranet_get_links` (Read),
`intranet_read_document` (Documents), `intranet_search` (Search), `intranet_screenshot` (Screenshots),
`intranet_list_sites`, `ping` (System) and `sharepoint_list`, `sharepoint_delete`, `sharepoint_upload_link`
(SharePoint write). Only the SharePoint write tools SHALL change a site; no tool SHALL run client-provided scripts.

#### Scenario: Listing on a fresh install
- **WHEN** a client calls `tools/list` on a fresh install
- **THEN** the seven read tools are listed and the SharePoint write tools are not (group Blocked)
