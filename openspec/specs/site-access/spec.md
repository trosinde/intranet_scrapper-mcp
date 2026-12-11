# site-access Specification

## Purpose
Site rules that decide every top-level navigation hop before it leaves the browser: patterns, Allowed / Ask / Blocked, the most specific rule, the default and built-in blocks.

## Requirements

### Requirement: Site rules
The user SHALL be able to define site rules, each with a pattern, a mode (Allowed, Ask, Blocked), an optional label,
an optional search URL template and an optional content selector. A pattern SHALL have the form `host[:port][/path]`;
the host MAY start with `*.` and then matches every subdomain but not the domain itself; the path is a prefix that
matches on segment boundaries. Host and path SHALL be compared case-insensitively; the scheme SHALL NOT matter.

#### Scenario: Exact host
- **WHEN** the rule `wiki.example.local` is Allowed
- **THEN** `https://wiki.example.local/display/LAB/Home` and `http://wiki.example.local/` are Allowed
- **AND** `https://dev.wiki.example.local/` is not matched by this rule

#### Scenario: Wildcard host
- **WHEN** the rule `*.example.local` is Ask
- **THEN** `https://jira.example.local/browse/LAB-1` matches it and `https://example.local/` does not

#### Scenario: Path on segment boundary
- **WHEN** the rule `contoso.sharepoint.com/sites/Lab` is Allowed
- **THEN** `https://contoso.sharepoint.com/sites/Lab/Shared%20Documents/a.docx` matches it
- **AND** `https://contoso.sharepoint.com/sites/Laboratory` does not

#### Scenario: Invalid pattern
- **WHEN** the user enters `*.com`, `*`, `https://`, a pattern with a query string or a wildcard inside the host
- **THEN** the rule is not saved and the field shows why

### Requirement: Most specific rule wins
For a URL the matching rule SHALL be chosen in this order: exact host before wildcard host; among wildcard hosts the
one with more labels; then the longer path prefix; on a tie the more restrictive mode (Blocked > Ask > Allowed). The
order of the rules in the list SHALL NOT matter.

#### Scenario: Exception inside an allowed site
- **WHEN** `wiki.example.local` is Allowed and `wiki.example.local/display/HR` is Blocked
- **THEN** `https://wiki.example.local/display/HR/Salaries` is Blocked and `https://wiki.example.local/display/LAB` is Allowed

#### Scenario: Exact host beats wildcard
- **WHEN** `*.example.local` is Blocked and `wiki.example.local` is Allowed
- **THEN** `https://wiki.example.local/` is Allowed and `https://hr.example.local/` is Blocked

### Requirement: Default for sites without a rule
A URL that no rule matches SHALL get the default mode, which the user can set to Ask (default) or Blocked. Allowed
SHALL NOT be offered as default.

#### Scenario: Fresh install
- **WHEN** no rule exists and a client calls `intranet_read_page` for `https://wiki.example.local/`
- **THEN** the call needs approval and the reason reads "No rule for wiki.example.local – default: Ask"

#### Scenario: Default Blocked
- **WHEN** the default is Blocked and no rule matches `https://new.example.local/`
- **THEN** the call is rejected with "Blocked: no rule for new.example.local" and the site appears under "New sites"

### Requirement: Built-in blocks
The following SHALL always be Blocked, whatever the rules say, and SHALL NOT be configurable: schemes other than
`http` and `https`; URLs with user name or password; `localhost`, loopback addresses (127.0.0.0/8, ::1); link-local
addresses (169.254.0.0/16, fe80::/10).

#### Scenario: Metadata address
- **WHEN** a client calls `intranet_read_page` with `http://169.254.169.254/latest/meta-data`
- **THEN** the call is rejected with "Blocked: link-local address" without starting a navigation, even if a rule allows `*`-like patterns

#### Scenario: File URL
- **WHEN** a client calls `intranet_read_page` with `file:///C:/Users/max/secret.txt`
- **THEN** the call is rejected with "Blocked: only http and https"

### Requirement: Every hop is checked
Every top-level navigation hop (the requested URL and each redirect) SHALL be decided before the request leaves the
browser. A Blocked hop SHALL abort the call; an Ask hop SHALL request approval for that hop. Sign-in hosts (editable
list, default `login.microsoftonline.com`, `login.windows.net`, `login.live.com`) SHALL pass as intermediate hops
without a rule. Requests for sub-resources (images, scripts, styles, fonts) SHALL NOT be decided.

#### Scenario: Redirect to a blocked site
- **WHEN** `https://go.example.local/x` (Allowed) redirects to `https://hr.example.local/` (Blocked)
- **THEN** the call fails with "Blocked: redirect to hr.example.local" and no request is sent to `hr.example.local`

#### Scenario: Single sign-on hop
- **WHEN** an Allowed SharePoint page redirects through `login.microsoftonline.com` and back with a valid session
- **THEN** the call succeeds without approval

#### Scenario: Session expired
- **WHEN** the navigation ends on a sign-in host
- **THEN** no content is returned, the call fails with "Sign-in needed for contoso.sharepoint.com – open Intranet MCP Manager and sign in" and the tray turns yellow

### Requirement: Links carry their mode
Wherever a tool returns URLs (links of a page, search results), each URL SHALL carry the mode that would apply now
(`allowed`, `ask`, `blocked`), so the client can avoid blocked sites.

#### Scenario: Link list
- **WHEN** `intranet_get_links` returns a link to `https://hr.example.local/` and that site is Blocked
- **THEN** the entry has `"access": "blocked"`

### Requirement: Rules apply at once
Adding, changing or deleting a rule SHALL apply to the next decision of every connected client without restart, and
SHALL be saved to `sites.json` in the data folder.

#### Scenario: Block while a client is connected
- **WHEN** the user blocks `wiki.example.local` while Claude Code is connected
- **THEN** the next `intranet_read_page` for that site from Claude Code is rejected

### Requirement: Test a URL
The Sites page SHALL offer a field "Test a URL" that shows the mode a URL would get and the rule or default that
decides it, without opening the URL.

#### Scenario: Test shows the deciding rule
- **WHEN** the user tests `https://wiki.example.local/display/HR/x` with the rules of the exception scenario
- **THEN** the page shows "Blocked – rule wiki.example.local/display/HR"
