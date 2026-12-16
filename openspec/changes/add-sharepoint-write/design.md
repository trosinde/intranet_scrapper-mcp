# Design

## D1 REST through the browser session, fixed templates

`IBrowser` gets one operation, `SharePointAsync(SharePointRequest, INavigationGuard)`, with a closed set of requests:
`ListFolder`, `RecycleFile`, `UploadTextFile`. Playwright implements them with `fetch` inside a page of the site
(`/_api/contextinfo` digest first, then the call); the request templates are in code, the client never sends a script,
a URL or a REST path. The navigation to the site page goes through the guard like every hop.

Alternatives: `execute_js` for clients (rejected: arbitrary code in a signed-in session), Microsoft Graph or PnP
(rejected: second sign-in, tenant consent), UI automation of the SharePoint web client (rejected: brittle).

## D2 Tools

| Tool | Parameters | Result |
|---|---|---|
| `sharepoint_list` | `folder` (name of a direct sub-folder of a write root; empty lists the root) | per item: `name`, `server_relative_url`, `id`, `size`, `modified`, `kind` (file/folder) |
| `sharepoint_delete` | `folder`, `dry_run = true`, `plan_id?` | dry run: items and `plan_id`; real call: recycled ids, skipped items with reason |
| `sharepoint_upload_link` | `folder`, `url`, `name?` (default `GitHub.url`), `overwrite = false` | file id, `server_relative_url` |

## D3 Two-step delete

1. `dry_run = true` lists the files in the folder and stores a plan in memory: client, folder, the items with id,
   size and modified time, valid 10 minutes, single use. It returns the `plan_id`.
2. `dry_run = false` needs the `plan_id`. The server lists the folder again; it recycles only items still equal to the
   plan (same id, size, modified time); new or changed items are skipped and reported. The approval dialog shows the
   folder and the item names of the plan.
3. Sub-folders are never deleted; they are listed as skipped.
4. Every item is recycled with `recycle()`; the result contains the recycle bin ids.

Alternative: a free-text confirmation parameter from the model (rejected: the model could invent it).

## D4 Path and name guard

Order of checks: a write root is configured; `folder` is one segment without `/`, `\`, `..`, `%`-escapes or control
characters; its name is not on the exclude list (case-insensitive); the final server-relative path is built by the
server from root and segment, never taken from the client; the items of a delete plan lie directly in that folder.
SharePoint resolves `..`, so no check relies on SharePoint refusing a path.

## D5 Links

`url` must be https and start with one of the configured `link_url_prefixes`; no credentials, no control characters.
`name` is checked against SharePoint's forbidden characters and must end with `.url` (added if missing). Content is
`[InternetShortcut]\r\nURL=<url>\r\n`. `overwrite = false` by default (SharePoint answers 400, mapped to
"already exists"); with `true` only an existing `.url` file is replaced.

## D6 Permissions and approval

New group **SharePoint write** with the three tools. `sharepoint_list` is read only but belongs to the group so that a
blocked group hides all three. Modes: Ask or Blocked, default Blocked (opt-in); Allowed is not offered. The effective
mode is the stricter of tool mode and site mode, as before. `sharepoint_delete` and `sharepoint_upload_link` always
ask when the group is on; `sharepoint_list` follows the group mode. The write roots are settings of the manager, not
of the client.

## D7 Audit

One record per call as before; for write tools the logged path is the site plus the folder path. The record has no file
names, link URLs or plan ids, and no item count or `dry_run` field (the audit record has fixed fields).

## D8 Configuration

`settings.json` gets `sharepoint.writeRoots[]`: `{ "siteUrl": "https://mt1.sharepoint.com/sites/AIMT-CH", "path": "/sites/AIMT-CH/Shared Documents/General/tools",
"exclude": ["opencode"], "linkUrlPrefixes": ["https://github.com/trosinde/"] }`. Empty by default; with no root every
write tool fails with "No write root configured – add one on the Tools page".

An optional `root` tool parameter selects the root; it is needed only if several roots exist. The browser has three typed
methods (list, recycle, upload) instead of one generic call; the fetch bootstraps on `<site>/_api/web?$select=Id`.
The listing tool needs no write dialog (it only reads); the group mode Ask applies to delete and upload.

## Open points (decision 0014)

- `.url` file versus a link item: `.url` chosen because the spike proved it and it needs no list schema.
- Folder set: any direct sub-folder except the exclude list, so new servers (`outlook-mcp`, `snow-mcp`) need no change.
- The bootstrap page for the `fetch` (a `_api` URL versus a library view) is checked in task 2.2.
