## MODIFIED Requirements

### Requirement: Modes per group and tool
Modes Allowed, Ask and Blocked SHALL be settable per tool group (Read, Documents, Search, Screenshots) and per tool; a
tool without its own mode SHALL inherit the group mode. The group SharePoint write SHALL offer only Ask and Blocked,
SHALL be Blocked on a fresh install and SHALL NOT become Allowed. The group System (`intranet_list_sites`, `ping`)
SHALL always be Allowed and SHALL NOT be configurable.

#### Scenario: Fresh install
- **WHEN** no settings exist
- **THEN** the groups Read, Documents, Search and Screenshots are Allowed, so only the site rules decide, and SharePoint write is Blocked

#### Scenario: Screenshots need approval
- **WHEN** group Screenshots is Ask and the site is Allowed
- **THEN** `intranet_screenshot` asks and `intranet_read_page` on the same site does not

#### Scenario: Write group cannot be Allowed
- **WHEN** the user opens the mode of the group SharePoint write
- **THEN** only Ask and Blocked are offered
