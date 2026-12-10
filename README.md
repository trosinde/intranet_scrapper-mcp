# Intranet MCP

Let your AI assistant read your intranet – and decide which parts it may see.

**Intranet MCP** connects MCP clients such as Claude Code, Claude Desktop, OpenCode and VS Code with the pages of your
intranet: SharePoint, Confluence, Jira, wikis, document portals. It reads them through Microsoft Edge with your own
Windows sign-in, so the AI sees what you can see – and only where you allow it.

> **Status:** v2 is being rebuilt (spec-driven, milestones in
> [`openspec/changes/rebuild-v2/tasks.md`](openspec/changes/rebuild-v2/tasks.md)). The current `main` is a foundation
> build without tools.

## What it does

- **Reads pages as Markdown**, lists links, reads PDF, Word, Excel and PowerPoint files, searches a site, takes
  screenshots. Only reads – it never clicks, types or submits anything.
- **Every site is Allowed, Ask or Blocked.** Rules like `wiki.example.local` or `wiki.example.local/display/HR`; the
  most specific rule wins. Sites without a rule ask first.
- **Decide from the log.** Every page an AI opened shows up in the log. Click **Set rule** on a row and choose page,
  path, site or domain. New sites are collected in one list for one-click decisions.
- **Approval dialog** with “Allow once”, “Deny”, “Always allow”, “Always block” – nothing is requested from a site
  before you answer.
- **Your sign-in, your computer.** Uses the installed Edge with its own profile; Windows sign-in works for intranet
  sites, SharePoint Online needs one visible sign-in. No cloud service, no administrator rights.

## Install

Download `IntranetMcp-win-Setup.exe` (or the portable zip) from the
[releases](https://github.com/trosinde/intranet_scrapper-mcp/releases), start it, then register Intranet MCP in your
MCP client from the page **MCP clients**. Details: [manual](docs/manual/README.md).

## Documentation

- [User manual](docs/manual/README.md)
- [Developer guide](docs/developer.md)
- [UI proposal](docs/ui-proposal/README.md)
- [Security policy](SECURITY.md) · [Contributing](CONTRIBUTING.md)

## Licence

MIT – see [LICENSE](LICENSE).
