# 0009 – Prozessmodell der MCP-Familie: Standard oder Manager mit Brücke

**Status:** entschieden (2026-12-11, Owner)

Für alle MCP-Server der Familie (AzDO, SonarQube, Polarion, Outlook, Intranet) gilt:

- **Standardmodell ist der Normalfall.** Der MCP-Client startet die Server-Exe selbst und spricht über stdio mit ihr;
  die Exe erledigt die Arbeit direkt, z. B. Web-API mit Token. Der Tray-Manager verwaltet nur Verbindungen, Rechte
  und Log und beantwortet Freigaben über eine Named Pipe; die eigentliche Arbeit hängt nicht an ihm. So arbeiten
  AzDO, SonarQube und Polarion, und so bleibt es.
- **Manager mit Brücke nur bei einer gemeinsamen Ressource**, und dann macht der Manager die Arbeit selbst: etwas, das es nur einmal geben darf, z. B. ein Outlook oder ein
  Browser-Profil mit Anmeldesitzung. Dann hält
  ein Tray-Manager diese Ressource, und der Client startet nur eine kleine Brücken-Exe, die über eine Named Pipe
  weiterreicht.
- **Ausnahmen heute:** Outlook MCP (ein laufendes Outlook) und Intranet MCP (ein Edge-Profil, gemeinsame
  Seitenregeln, Freigaben und Log, siehe 0002).
- **Angleichen heisst** SDK, Projektdatei, Pipelines, Release, Signierung, Handbuch und Repo-Absicherung – nicht das
  Prozessmodell. Ein Server wechselt nur dann auf Manager mit Brücke, wenn er eine gemeinsame Ressource bekommt.

Verworfen:
- Manager mit Brücke für alle: mehr bewegliche Teile (Manager muss laufen, alles über die Pipe) ohne Nutzen, wo
  jeder Prozess für sich arbeiten kann.
- Intranet ohne Manager (jeder Client eigener Browser): eigene Anmeldung, eigene Regeln und eigenes Log pro Client.
- Manager mit lokalem HTTP-Endpunkt statt Brücke: spart die Brücke, verlangt aber einen abgesicherten Port; bei
  Bedarf eigener Change.
