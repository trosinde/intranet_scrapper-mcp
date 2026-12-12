# 0011 – Seite „MCP clients“ wie AzDO MCP

**Status:** entschieden (2026-12-12, Owner, Change `unify-client-setup`)

Die Client-Seite aller MCP-Server der Familie ist gleich; AzDO MCP (ab v2.8.0) ist die Vorlage. Texte, Status,
Prompt-Regeln und Verhalten werden 1:1 übernommen, eigen sind nur Produktname, Servername, Programmpfad, Geheimnisse und
Testfrage. Wo die Vorlage bisherigen Regeln dieses Repos widersprach, gilt die Vorlage:

- **Claude Code über „Run“.** Der Manager ruft `claude mcp add --scope user intranet -- "<exe>" --stdio` auf, statt
  `~/.claude.json` selbst zu schreiben. Das ersetzt den Abschnitt „Client-Einrichtung“ von 0007. Die CLI legt keine
  Sicherung an; die Sicherungspflicht gilt für Dateien, die der Manager selbst schreibt.
- **Kein „Remove“.** Einträge werden mit `claude mcp remove --scope user intranet` oder von Hand entfernt.
- **Kein Status „Program folder moved“.** „check“ heisst nur: Eintrag bei OpenCode auf beiden Ebenen. Die portable
  Version weist neben dem Programmpfad darauf hin, dass der Server nach dem Verschieben neu hinzugefügt werden muss.

Die Nummer 0010 ist für den offenen Change `add-browser-tests-to-ci` reserviert.
