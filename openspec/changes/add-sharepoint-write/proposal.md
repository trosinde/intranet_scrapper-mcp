# Proposal

## Why

An agent shall tidy SharePoint folders (empty the per-server folders under `/General/tools`, put a link to the GitHub
project into each) but the server can only read. The owner approved a narrow, guarded write path as a deviation from
the "read only" constraint in `openspec/config.yaml`.

Spikes (2026-12-16, headless Edge with a fresh profile, scratch folder `_spike-tmp`) showed:

- SharePoint REST works with the browser session: JSON lists with name, size, id and date; `POST _api/contextinfo`
  gives a 30-minute digest; no client-provided JavaScript is needed.
- `Files/add(overwrite=false)` uploads a `.url` file (special characters work), refuses an existing name (400);
  `recycle()` moves files and folders to the recycle bin (restorable).
- SharePoint resolves `..` itself (`_spike-tmp/../opencode` returned `opencode`), so the path limits must be enforced
  by the server.

## What changes

- Three tools in a new group **SharePoint write**: `sharepoint_list`, `sharepoint_delete` and `sharepoint_upload_link`.
- `sharepoint_delete` works in two steps: `dry_run` (default) lists and returns a plan; the real call needs the plan,
  an approval dialog that shows the list, and moves the files to the recycle bin. Nothing is deleted for good.
- Only configured **write roots** (for example `/sites/AIMT-CH/Shared Documents/General/tools`) and only their direct
  sub-folders; an exclude list (`opencode`) and loose files in the root stay untouched.
- Links only to configured URL prefixes (for example `https://github.com/trosinde/`).
- Group mode Blocked by default, never Allowed; site rules still apply (the stricter wins).
- A new browser operation with fixed REST templates in `IBrowser`; no `execute_js`.
- Audit records for every write call; manual, decision 0014 and the constraint in `openspec/config.yaml`.

## Out of scope

- Generic write access, rename, move, copy, create folder, upload of other file types, permanent delete or emptying
  the recycle bin.
- Write access outside the write roots, to Confluence, Jira or any other site type.
- Microsoft Graph or PnP access, a general `execute_js`.
- SharePoint link items (list items of type link); `.url` files only.

## Impact

- `IntranetMcp.Core`: `IBrowser.SharePointAsync`, `Tools/SharePoint*`, `Permissions` (group), `Access` (write guard),
  `Audit`; `IntranetMcp.Browser` (Playwright implementation), `IntranetMcp.Fake`, `IntranetMcp.Manager` (Tools page,
  approval dialog list, write roots).
- Specs: new `sharepoint-write`; changed `intranet-tools`, `tool-permissions`; added requirements in `approval-flow`
  and `audit-log`.
