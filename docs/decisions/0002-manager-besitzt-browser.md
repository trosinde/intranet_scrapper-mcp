# 0002 – Der Manager besitzt den Browser

**Status:** Vorschlag (Change `rebuild-v2`, Design D1)

Ein Edge-Profil kann nur von einem Prozess geöffnet werden. Deshalb hält `IntranetMcpManager.exe` den einen Browser,
die Seitenregeln, Freigaben und das Log; jeder MCP-Client startet nur die Brücke `IntranetMcp.exe --stdio`, die über
eine Named Pipe (nur aktueller Benutzer) mit dem Manager spricht – wie bei Outlook MCP. Läuft der Manager nicht,
startet ihn die Brücke.

Verworfen:
- Ein Browser pro Server-Prozess (wie AzDO MCP): zwei Clients sperren sich gegenseitig das Profil, doppelte Anmeldung.
- Ein Edge mit Remote-Debugging-Port für alle: offener Port auf localhost, den jeder lokale Prozess nutzen könnte.
