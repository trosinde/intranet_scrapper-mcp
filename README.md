# Intranet MCP

Let your AI assistant read your intranet – and decide which parts it may see.

**Intranet MCP** connects MCP clients such as Claude Code, Claude Desktop, GitHub Copilot (CLI or VS Code) and OpenCode
with the pages of your intranet: SharePoint, Confluence, Jira, wikis, document portals. It reads them through Microsoft
Edge with your own Windows sign-in, so the AI sees what you can see – and only where you allow it.

> **Download:** [latest release](https://github.com/trosinde/intranet_scrapper-mcp/releases/latest) – setup,
> portable zip and the manual as PDF.

![Intranet MCP Manager – overview with status, new sites, most used sites and recent activity](docs/manual/images/page-overview.png)

## What it does

- **Reads pages as Markdown**, lists links, reads PDF, Word, Excel and PowerPoint files, searches a site, takes
  screenshots. Only reads – it never clicks, types or submits anything.
- **Your sign-in, your computer.** Uses the installed Edge with its own profile; Windows sign-in works for intranet
  sites and, on many company computers, for SharePoint Online; other sites need one visible sign-in. No cloud service,
  no administrator rights.

### Every site is Allowed, Ask or Blocked

Rules like `wiki.example.local` or `wiki.example.local/display/HR`; the most specific rule wins. Sites without a rule
ask first and show up under **New sites** for a one-click decision. **Test a URL** shows which rule decides.

![Sites page with the default for sites without a rule, new sites, URL test and the rule table](docs/manual/images/page-sites.png)

### Decide from the log

Every page an AI opened shows up in the log with the rule that decided and the mode that would apply now. Select a
row and click **Set rule** for the page, a path, the site or the domain.

![Log page with result, deciding rule and Set rule](docs/manual/images/page-log.png)

### Nothing is read before you answer

For a site set to Ask, a dialog (and a toast) asks first: **Allow once**, **Deny**, or remember the answer for the
page, a path, the site or the domain.

![Approval dialog for a page of jira.example.local](docs/manual/images/approval.png)

### One click for your assistant

The page **MCP clients** adds the server to Claude Code, Claude Desktop, GitHub Copilot CLI, VS Code or OpenCode (1.x and
2.x) with one click – without editing JSON by hand. Or copy a ready prompt, and the assistant sets up the server itself,
also for OpenCode in WSL.

![Page MCP clients with one card each for Claude, GitHub Copilot and OpenCode, a toggle between command-line and desktop variant and their setup status](docs/manual/images/page-clients.png)

## Install

Download `IntranetMcp-win-Setup.exe` (or the portable zip) from the
[releases](https://github.com/trosinde/intranet_scrapper-mcp/releases), start it, then add Intranet MCP to your
MCP client from the page **MCP clients**. Details: [manual](docs/manual/README.md).

## Documentation

- [User manual](docs/manual/README.md)
- [Developer guide](docs/developer.md)
- [UI proposal](docs/ui-proposal/README.md)
- [Security policy](SECURITY.md) · [Contributing](CONTRIBUTING.md)

## Licence

MIT – see [LICENSE](LICENSE).
