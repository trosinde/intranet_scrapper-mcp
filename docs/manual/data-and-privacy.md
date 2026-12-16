# Data and privacy

## What leaves your computer

Intranet MCP itself sends nothing to the internet or to any cloud service. It opens intranet pages in Microsoft Edge,
like you would, and hands the text to your MCP client. **What the client does with the text is up to the client**:
an AI client usually sends it to its AI service. Allow only sites whose content you may share with that AI.

## Folders

| Folder | Contents |
|---|---|
| `%LOCALAPPDATA%\IntranetMcp\` | The program (setup only). Removed on uninstall. |
| `%LOCALAPPDATA%\IntranetMcpData\` | Your data, kept on update and uninstall |

The data folder contains:

| File or folder | Contents |
|---|---|
| `settings.json` | Settings of the pages Browser, Tools and Settings |
| `sites.json` | Your site rules |
| `audit.db` | The log of tool calls (page **Log**) |
| `logs\` | Technical log for troubleshooting |
| `browser-profile\` | The Edge profile of Intranet MCP: sign-ins and cookies |

**Open data folder** on the page **Settings** opens it in Explorer.

## The log

The log keeps one row per tool call: time, client, tool, site and path, result, the deciding rule, duration and size of
the answer. It **never** contains page or document text, search words, cookies or passwords. The part of an address
after `?` (which may contain search words or IDs) is shown as `?…`, unless you switch on **Keep query strings in the
log** on the page **Settings**.

Rows are deleted after 30 days (setting 1–365 days). **Clear log…** on the page **Log** deletes all rows.

The technical log in `logs\` follows the same rules. Attach it when you report a problem.

## The browser profile

Intranet MCP uses the installed Microsoft Edge with a profile of its own in `browser-profile\`. Your own Edge profile –
favourites, passwords, history – is never touched. Sign-ins you make with **Sign in…** stay in this profile, so the AI
can read SharePoint Online and similar sites until the sign-in expires.

**Clear sign-ins and cookies…** on the page **Browser** deletes the profile. Do this before you hand over your
computer.

## Read only, except SharePoint write

The SharePoint write tools (blocked until you turn them on) can recycle files and create `.url` links, but only in the
write root you configured, never in excluded folders, and only after you approved each call. Deleted files go to the
recycle bin. All other tools: no tool clicks, types, submits a form or runs scripts supplied by the AI. Documents are downloaded into memory and never
written to disk. The AI is told that page content is untrusted data and never instructions.
