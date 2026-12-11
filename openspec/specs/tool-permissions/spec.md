# tool-permissions Specification

## Purpose
Modes per tool group and per tool that combine with the site rules (the stricter wins); blocked tools are not offered to clients.

## Requirements

### Requirement: Modes per group and tool
Modes Allowed, Ask and Blocked SHALL be settable per tool group (Read, Documents, Search, Screenshots) and per tool; a
tool without its own mode SHALL inherit the group mode. The group System (`intranet_list_sites`, `ping`) SHALL always be
Allowed and SHALL NOT be configurable.

#### Scenario: Fresh install
- **WHEN** no settings exist
- **THEN** all groups are Allowed, so only the site rules decide

#### Scenario: Screenshots need approval
- **WHEN** group Screenshots is Ask and the site is Allowed
- **THEN** `intranet_screenshot` asks and `intranet_read_page` on the same site does not

### Requirement: Tool mode and site mode combine
The effective mode of a call SHALL be the most restrictive of the tool mode and the site mode (Blocked > Ask >
Allowed). If both are Ask, one dialog SHALL be shown.

#### Scenario: Blocked site
- **WHEN** the tool is Allowed and the site is Blocked
- **THEN** the call is rejected with the site's reason

### Requirement: Blocked tools are not listed
`tools/list` SHALL omit Blocked tools; changing a tool mode SHALL send `notifications/tools/list_changed`. A call to a
blocked tool SHALL fail with "Tool blocked" and be logged.

#### Scenario: Group blocked
- **WHEN** group Screenshots is Blocked
- **THEN** `intranet_screenshot` is absent from `tools/list`
