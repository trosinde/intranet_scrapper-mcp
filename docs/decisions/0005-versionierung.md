# 0005 – Versionierung

**Status:** entschieden (2026-12-10), wie Outlook MCP

Lokale Builds sind `0.0.0-dev`; CI und Release geben `-p:Version=<tag>` mit. Tags `vX.Y.Z` sind Releases (signiert),
Tags mit `-` (z. B. `v2.0.0-rc.1`) Vorabversionen (dürfen unsigniert sein). v2 startet bei `2.0.0`, weil v1 existiert.
Tags nur nach Rückfrage beim Owner.
