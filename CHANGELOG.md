# Changelog

## Unreleased

- Foundation of v2: repository files, CI, release and signing scripts, repository setup, solution skeleton,
  OpenSpec change `rebuild-v2` with all capabilities, UI proposal and icons.
- Core (M2): site rules with most-specific match, default and built-in blocks; `sites.json` with import and export;
  tool permissions; approval broker with coalescing, remembered scopes, session allowances and timeout; navigation
  guard for every hop; SQLite log with redaction, filters, retention, CSV and new sites; the seven read-only tools on
  `IBrowser`; in-memory browser `IntranetMcp.Fake` with contract tests.
- Browser (M3): `PlaywrightBrowser` with the installed Edge, persistent profile, headless, idle close, tab limit and
  page timeout without approval time; every main-frame hop including HTTP redirects checked through the DevTools
  Fetch domain before it is sent; main-content script; downloads into memory; sign-in window and clearing the
  profile; PDF, Word, Excel and PowerPoint text with PdfPig and OpenXml; contract tests against a real browser.
- Manager and bridge (M4): `IntranetMcp.exe --stdio` relays to the manager over a user-only pipe, starts it on
  demand and answers with "Intranet MCP Manager could not be started" if that fails; single instance, autostart,
  Velopack hooks, technical log; pages Overview, Sites, Log, Browser, Tools, MCP clients and Settings; approval dialog
  with countdown, remember scopes and toast; tray icon with status dot and menu; registering in Claude Code, Claude
  Desktop, OpenCode and VS Code with backup; `tools/Screenshots` and `screenshots.yml`.
