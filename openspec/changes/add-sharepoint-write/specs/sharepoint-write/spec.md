## ADDED Requirements

### Requirement: Write roots
The tools SHALL work only below write roots configured in the manager (path, exclude list, link URL prefixes). With no
write root every tool SHALL fail with "No write root configured – add one on the Tools page".

#### Scenario: No root
- **WHEN** no write root is configured
- **THEN** every tool fails with that message and nothing is sent to the site

### Requirement: Folder argument
A `folder` argument SHALL be exactly one path segment naming a direct sub-folder of a root; the server SHALL build the
full path itself. A segment that contains `/`, `\`, `..`, `%` or control characters, or is on the exclude list
(case-insensitive), SHALL be refused before any request is sent.

#### Scenario: Excluded folder
- **WHEN** the exclude list holds `opencode` and a client calls `sharepoint_delete` with folder `OpenCode`
- **THEN** the call fails with "Folder is excluded" and nothing is sent to the site

#### Scenario: Path escape
- **WHEN** a client passes the folder `azdo-mcp/../opencode` or `..`
- **THEN** the call fails with "Invalid folder" and nothing is sent to the site

### Requirement: List a folder
`sharepoint_list(folder?)` SHALL return the files and sub-folders directly in the folder with `name`,
`server_relative_url`, `id`, `size`, `modified` and `kind`. Loose files in the root SHALL be listed but SHALL NOT be
reachable by the other tools.

#### Scenario: Folder with files
- **WHEN** `azdo-mcp` holds three files
- **THEN** the result has three items of kind "file" with size and id

### Requirement: Delete in two steps
`sharepoint_delete(folder, dry_run = true, plan_id?)` with `dry_run` true SHALL change nothing and SHALL return the
files of the folder and a single-use `plan_id` valid for 10 minutes, bound to the client and the folder.

#### Scenario: Dry run
- **WHEN** a client calls with `dry_run` true
- **THEN** no request that changes the site is sent and the result holds the plan

### Requirement: Delete to the recycle bin
With `dry_run` false the call SHALL require a valid `plan_id` and the approval of the user, and SHALL move only the
files still equal to the plan (id, size, modified time) to the recycle bin. Sub-folders and changed or new files SHALL
be skipped and reported. Nothing SHALL be deleted permanently.

#### Scenario: No plan
- **WHEN** a client calls with `dry_run` false and no valid `plan_id`
- **THEN** the call fails with "Run a dry run first" and nothing is changed

#### Scenario: File added after the plan
- **WHEN** a new file appears between the dry run and the real call
- **THEN** the new file is reported as skipped and stays in the folder

#### Scenario: User denies
- **WHEN** the user clicks "Deny" in the dialog
- **THEN** nothing is changed and the call fails with "Denied by the user"

### Requirement: Upload a link file
`sharepoint_upload_link(folder, url, name?, overwrite = false)` SHALL create an Internet shortcut file
(`[InternetShortcut]` with `URL=`) named `name` (default `GitHub.url`, `.url` added if missing) in the folder. The URL
SHALL be https and start with a configured link URL prefix. Without `overwrite` an existing file SHALL cause the error
"File already exists" and stay unchanged; with `overwrite` only an existing `.url` file SHALL be replaced.

#### Scenario: Link created
- **WHEN** the prefix `https://github.com/trosinde/` is configured and the URL is `https://github.com/trosinde/azdo-mcp`
- **THEN** `GitHub.url` with that URL exists in the folder

#### Scenario: Foreign URL
- **WHEN** the URL is `https://example.org/x`
- **THEN** the call fails with "URL not allowed" and nothing is sent to the site

#### Scenario: Name exists
- **WHEN** `GitHub.url` already exists and `overwrite` is false
- **THEN** the call fails with "File already exists"

### Requirement: Fixed requests only
The browser SHALL send only the requests of the three tools (list, recycle file, upload text file) with templates from
the code. Clients SHALL NOT be able to send a URL, a REST path, a header or a script.

#### Scenario: Apostrophe in a name
- **WHEN** a file is named `intranet's mcp.url`
- **THEN** the request doubles the apostrophe and the file is found
