# 0007 – Hop-Prüfung über DevTools-Fetch, Client-Einrichtung per Datei

**Status:** entschieden (2026-12-11, bei der Umsetzung von M3/M4)

**Hop-Prüfung.** Playwright-Routes sehen die Requests von HTTP-Weiterleitungen nicht („the handler will only be
called for the first url if the response is a redirect“). Damit wäre D5 (jeder Hop wird vor dem Senden geprüft) nicht
erfüllt. Der Adapter nutzt deshalb pro Tab eine eigene DevTools-Sitzung mit `Fetch.enable` für Dokumente: Chromium
hält jeden Request des Hauptframes an, auch nach einem Redirect, und der Navigation Guard entscheidet, bevor er
rausgeht. Downloads für `intranet_read_document` werden an der Antwort angehalten und direkt in den Speicher gelesen;
die Navigation wird danach abgebrochen, es entsteht keine Datei. Wartezeit auf eine Freigabe zählt nicht zum
Seiten-Timeout.

**Client-Einrichtung** (ersetzt durch 0011)**.** „Register“ schreibt für alle vier Clients direkt in die Benutzerkonfiguration (Claude Code
`~/.claude.json`, Claude Desktop, VS Code `mcp.json`, OpenCode `~/.config/opencode/opencode.json[c]`), jeweils mit
Sicherungskopie und nur dem Eintrag `intranet`. Anders als Outlook MCP wird für Claude Code nicht die `claude`-CLI
aufgerufen: die Spezifikation verlangt eine Sicherung, und die CLI macht keine. OpenCode wird unter Windows erkannt;
für OpenCode in WSL steht der passende Eintrag (Pfad unter `/mnt/c`) im kopierbaren Setup-Prompt.

**Bridge ohne Manager.** Kann `IntranetMcp.exe --stdio` den Manager nicht starten, beantwortet sie jede
JSON-RPC-Anfrage mit dem Fehler „Intranet MCP Manager could not be started“, statt den Client hängen zu lassen.
