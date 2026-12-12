# Changelog

## Unreleased

## 2.2.0 – 2026-12-12

- Fixed: on-prem sites with Windows sign-in often failed with `ERR_UNEXPECTED`. Edge now runs without HTTP/2, over which
  servers do not accept Kerberos and NTLM.
- Sites that ask for the Windows sign-in and do not get it now fail with `SIGN_IN_NEEDED` and name the setting to check,
  instead of `NAVIGATION_FAILED … ERR_INVALID_AUTH_CREDENTIALS` (change `windows-sign-in-from-site-rules`).
- New: **Sign in…** per site on the Sites page and for the selected row in the Log.
- The Browser page and the manual say that **Windows sign-in for** replaces the Windows intranet zone: with an entry,
  only the listed sites get the Windows sign-in.

## 2.1.0 – 2026-12-12

- MCP clients page as in the other MCP managers (change `unify-client-setup`): one card per tool – Claude, GitHub
  Copilot, OpenCode – with a toggle between command-line and desktop variant and a status dot on each half; folded setup
  prompt (**Show prompt**, **Copy prompt**); test question on every side instead of the list "Try it".
- New: GitHub Copilot CLI, OpenCode in WSL (entry and prompt with the `/mnt/c/…` path), VS Code workspace file.
- OpenCode 1.x and 2.x: the entry goes to the level the file already uses (`mcp` or `mcp` → `servers`); "check" when it
  is on both.
- Overview lists all supported clients with "active", "set up" or "not set up".
- Changed: Claude Code is added with "Run" (`claude mcp add`). "Register", "Remove", "Copy configuration" and the state
  "Program folder moved" are gone; the manual says how to remove an entry.

## 2.0.0 – 2026-12-11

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
