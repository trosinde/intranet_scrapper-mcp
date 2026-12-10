# Changelog

## Unreleased

- Foundation of v2: repository files, CI, release and signing scripts, repository setup, solution skeleton,
  OpenSpec change `rebuild-v2` with all capabilities, UI proposal and icons.
- Core (M2): site rules with most-specific match, default and built-in blocks; `sites.json` with import and export;
  tool permissions; approval broker with coalescing, remembered scopes, session allowances and timeout; navigation
  guard for every hop; SQLite log with redaction, filters, retention, CSV and new sites; the seven read-only tools on
  `IBrowser`; in-memory browser `IntranetMcp.Fake` with contract tests.
