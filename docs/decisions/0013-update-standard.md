# 0013 – Update-Standard der MCP-Familie

Datum: 2026-12-15 · Status: angenommen (Change `align-updates`, Owner-Auftrag 2026-12-15)

## Kontext
Alle sieben MCP-Server sollen Updates gleich finden, anbieten und installieren; Vorlage ist Polarion MCP. Intranet
MCP hatte Velopack nur für Setup-Hooks, aber keine Update-Prüfung: Updates gingen nur über ein neues Setup von Hand.

## Entscheidung
- Quelle fest: GitHub-Releases von `trosinde/intranet_scrapper-mcp`; keine `update.json` (wie Outlook MCP).
- Prüfung still beim Start und alle 6 Stunden, nur in der installierten Kopie; Ergebnis in der Fusszeile.
- «Install update» in der Fusszeile fragt mit Ja/Nein; Vorabversionen nur für eine Vorabversion.
- Vor dem Tausch schliesst der Manager Edge selbst (Edge liegt nicht im Installationsordner); die Brücken
  (`IntranetMcp.exe`) beendet Velopack. Neustart mit `--autostart`, also ohne Fenster im Tray.
- Code wie bei Outlook MCP (`UpdateService`, `UpdateCheck`, `UpdatePolicy` in Core); Texte englisch im Code, weil der
  Manager keine Ressourcendatei hat.
