# Intranet Scraper MCP v2 – OpenSpec für die Neuimplementierung

> Markdown-Export des Claude-Docs-Dokuments https://claude.ai/artifact/UGRvxDTqrwZbKPrfwQSqng (Stand rev 15, 2026-11-11).
> Das eingebettete Architekturdiagramm ist im Export nur als Platzhalter enthalten.
> Der config.yaml-Block sowie die Spec- und Change-Blöcke stehen nicht doppelt hier, sondern in
> `openspec/config.yaml` und `openspec/changes/*/` (Inhalt aus dem Dokument übernommen).

Nov 11, 2026 · @Thorsten Rosin

## Ziel und Ausgangslage

v2 baut den Intranet Scraper vollständig neu: gleicher Funktionsumfang, aber auf dem Stack und mit den Konventionen von AzDO MCP v2. Ziel ist ein Werkzeug, das ohne Admin-Rechte installiert und betrieben wird und bei dem die KI riskante Aktionen nur nach Freigabe ausführt.

**Was v1 heute macht:** Die KI ruft Intranet-Seiten (SharePoint, Wikis) über Edge mit Windows-Anmeldung (NTLM/Kerberos) ab und erhält Text, Bilder, Screenshots oder PDF-Inhalte zurück. Ein Tray-Prozess hält den Browser. Pro KI-Sitzung startet ein `--mcp`-Adapter, der über eine Named Pipe an diesen Prozess weiterleitet.

| Thema | v1 (Code-Stand im ZIP) | Folge |
| --- | --- | --- |
| Laufzeit | .NET Framework 4.8, WinForms | Altes Framework, kein offizielles MCP-SDK |
| MCP-Protokoll | Eigenbau, rund 1000 Zeilen, Version 2024-11-05 | Wartung liegt bei uns, neue Protokollversionen fehlen |
| Programm | Ein `.exe` mit Tray-Modus und `--mcp`-Modus | Tray und Adapter teilen alle Abhängigkeiten |
| Named Pipe | Ohne Zugriffsregeln angelegt | Zugriffsschutz nicht explizit auf den eigenen Benutzer beschränkt |
| Tools | 7 Tools, darunter `intranet_execute_js` ohne Rückfrage | Die KI kann beliebigen Code in der angemeldeten Sitzung ausführen |
| PDF | iText7 | AGPL-Lizenz, im Firmeneinsatz heikel |
| Browser | Playwright 1.40, Edge-Kanal, eigenes Profil, sichtbares Fenster | `playwright install msedge` verlangt Admin-Rechte |
| Installation | PowerShell-Skripte, laut Anleitung als Administrator | Kein sauberes Paket, keine Updates |
| Autostart | HKCU-Run | Bleibt so |
| Tests | Keine | Kein Schutz bei Änderungen |

**Ziele für v2:**

- Alle 7 Tools mit gleichem Verhalten, ergänzt um Freigabestufen pro Tool.
- Installation und Betrieb pro Benutzer, ohne Admin-Rechte, mit Updates.
- Offizielles C#-MCP-SDK statt Eigenbau.
- Kern unter Linux testbar, Browser-Teil auf Windows.
- Keine AGPL-Abhängigkeit.
- Entwicklung spec-driven mit OpenSpec, Specs und Code auf Englisch, UI-Texte auf Deutsch mit «ss».

## Entscheidungen

v2 übernimmt den Stack von AzDO MCP v2 eins zu eins. Neu sind nur die Teile, die der Browser braucht. Der Produktname in Code und Pfaden ist **IntranetMcp**.

&#91;embedded content: Architektur v2 · Adapter, Manager, Browser\]

Jede KI-Sitzung startet ihren eigenen Adapter. Alle Aufrufe laufen über Freigaben und Host-Liste zum einen Edge im Manager.

| Thema | Wahl für v2 | Verworfen, Grund |
| --- | --- | --- |
| Laufzeit | .NET 10 LTS, self-contained, win-x64 | Framework-abhängig: Runtime-Installation nötig |
| Oberfläche | WPF, MVVM mit CommunityToolkit.Mvvm, Tray mit H.NotifyIcon.Wpf | WinForms (Altbestand), Web-UI (verworfen wie bei AzDO) |
| MCP | Offizielles SDK `ModelContextProtocol`, Transport stdio | Eigenbau aus v1 |
| Prozesse | `IntranetMcp.Manager.exe` hält Tray und den einzigen Browser. `intranet-mcp.exe --stdio` ist ein dünner Adapter pro KI-Sitzung. | Browser pro Sitzung: Profil-Sperren und mehrfacher Login |
| Verbindung Adapter zu Manager | Named Pipe, Zugriff nur für die SID des angemeldeten Benutzers | TCP auf localhost: jeder lokale Prozess kann verbinden |
| Browser | `Microsoft.Playwright` aktuell, Kanal `msedge` (installierter Edge), eigenes Profil | `playwright install msedge` (braucht Admin), mitgeliefertes Chromium (Firmen-Richtlinien greifen nicht) |
| PDF | UglyToad.PdfPig (Apache 2.0) | iText7 (AGPL) |
| HTML zu Markdown | ReverseMarkdown (MIT), bleibt | – |
| Logging | Microsoft.Extensions.Logging, Datei-Log mit Rotation in `%LOCALAPPDATA%\IntranetMcp\logs` | Konsole: stdout ist der MCP-Kanal |
| Installation | Velopack-Setup pro Benutzer nach `%LOCALAPPDATA%\IntranetMcp`, Updates, dazu ein portables ZIP | MSIX (braucht Signaturzertifikat), PowerShell-Skripte |
| Autostart | HKCU-Run, im Manager schaltbar | Geplanter Task (unnötig komplex) |
| Tests | xUnit. Core-Tests laufen unter Linux, Browser-Tests nur auf Windows | – |
| Entwicklung | OpenSpec, 5 Changes in fester Reihenfolge | – |
| Produktgrenze | Eigenständiges Produkt mit denselben Konventionen wie AzDO MCP v2 | Gemeinsamer Manager für beide Server: offen, siehe Risiken |

**Neu gegenüber v1, aus Sicherheitsgründen:**

- **Host-Liste:** Abruf und Windows-Anmeldung nur für eingetragene Hosts. v1 schickt die Anmeldung an jede Seite und erlaubt Kerberos-Delegation überallhin.
- **Freigabestufen pro Tool:** Erlaubt, Nachfragen, Gesperrt. `intranet_execute_js` steht standardmässig auf Nachfragen.
- **Dateizugriff nur im Download-Ordner:** `savePath` und `filePath` aus v1 erlauben heute beliebige Pfade.
- **Grössengrenzen** für Antworten, Bilder und PDFs, damit die KI-Sitzung nicht überläuft.

## OpenSpec-Projektkontext

Diese Datei kommt als `openspec/config.yaml` ins Repo. OpenSpec gibt sie bei jedem Proposal, jeder Spec und jedem Task an die KI weiter. Stack und Regeln müssen deshalb nur hier stehen.

Inhalt: siehe [`openspec/config.yaml`](../openspec/config.yaml) (unverändert übernommen).

## Capabilities und Specs

v2 hat 8 Capabilities. Jede wird zu einer Datei `openspec/specs/<capability>/spec.md`. Tool-Namen und Parameter bleiben wie in v1, damit bestehende Prompts weiter funktionieren.

| Capability | Inhalt | Change |
| --- | --- | --- |
| `mcp-adapter` | stdio-Adapter, Handshake, Weiterleitung an den Manager | add-core-and-adapter |
| `host-allowlist` | Welche Hosts abgerufen werden und die Anmeldung erhalten | add-core-and-adapter |
| `browser-session` | Ein Edge mit eigenem Profil, Start, Neustart, Aufräumen | add-browser-tools |
| `page-extraction` | fetch\_page, extract\_text, extract\_images, screenshot | add-browser-tools |
| `pdf-handling` | download\_pdf, extract\_pdf\_text im Download-Ordner | add-browser-tools |
| `tool-permissions` | Freigabestufen, Rückfrage, execute\_js | add-tool-permissions |
| `tray-manager` | Tray, Fenster, Autostart, Client-Einbindung | add-tray-manager |
| `windows-packaging` | Velopack, portables ZIP, Updates | add-windows-packaging |

Die Spec-Blöcke liegen als Deltas unter `openspec/changes/<change>/specs/<capability>/spec.md`.

## Changes

Die Arbeit läuft in 5 Changes, jeder baut auf dem vorherigen auf. Nach Change 2 ist v2 bereits nutzbar und kann v1 im Alltag ersetzen. Jeder Block ergibt `openspec/changes/<name>/proposal.md` und `tasks.md`. Die Specs aus dem vorherigen Abschnitt kommen als Delta in den jeweiligen Change.

1. **add-core-and-adapter**: Solution, Core, stdio-Adapter, Pipe, Host-Liste
2. **add-browser-tools**: Browser-Sitzung, alle 7 Tools, PDF; Manager zuerst ohne Oberfläche
3. **add-tool-permissions**: Freigabestufen, Rückfrage, Aufruf-Protokoll
4. **add-tray-manager**: Tray und WPF-Fenster nach dem Design
5. **add-windows-packaging**: Velopack, portables ZIP, Updates, Migration von v1

Vorlage für Change 4 ist das Design [IntranetMcp Manager – UI-Proposal](https://claude.ai/artifact/U9ZnxZeM65gFPxY3hJL8ty): sechs Fenster in der Optik des AzDO MCP Managers (Übersicht, Hosts & Anmeldung, Tools & Rechte, MCP-Clients, Protokoll, Tray mit Freigabe).

## Migration und Abnahme

v2 ersetzt v1, ohne dass die KI-Clients etwas merken: gleiche Tool-Namen, gleiche Parameter (ausser `savePath`/`filePath`). Geändert wird nur der Startbefehl in der Client-Konfiguration.

| v1 | v2 |
| --- | --- |
| `%APPDATA%\McpIntranetScraper\McpIntranetScraper.exe --mcp` | `%LOCALAPPDATA%\IntranetMcp\current\intranet-mcp.exe --stdio` |
| `intranet_download_pdf(url, savePath)` | `intranet_download_pdf(url, fileName?)` |
| `intranet_extract_pdf_text(filePath)` | `intranet_extract_pdf_text(fileName)` |
| Login im Profil `EdgeProfile-MCP` | Einmal neu anmelden über «Anmelden» im Manager |

**Abnahme v2, alles auf einem Standard-Benutzerkonto ohne Admin-Rechte:**

- [ ] Installation, Update und Deinstallation ohne UAC-Abfrage
- [ ] Claude Code (Windows) und OpenCode (WSL2) rufen alle 7 Tools erfolgreich auf
- [ ] 10 Referenzseiten liefern mindestens den gleichen Text wie v1 (SharePoint Modern, Wiki, Jira/Confluence on-prem, PDF)
- [ ] Ein Host ausserhalb der Liste wird blockiert, auch über eine Weiterleitung
- [ ] `intranet_execute_js` fragt nach, ohne Antwort ist es nach 60 s abgelehnt
- [ ] `fileName` mit `..\` wird abgewiesen
- [ ] Ein Prozess eines anderen Windows-Benutzers kann die Pipe nicht öffnen
- [ ] Drei parallele KI-Sitzungen arbeiten mit einem Browser
- [ ] Lizenzprüfung: keine Abhängigkeit unter GPL oder AGPL
- [ ] `openspec validate --all` ohne Fehler, alle Changes archiviert

## Risiken und offene Punkte

| Punkt | Folge | Vorschlag |
| --- | --- | --- |
| AppLocker/WDAC sperrt Programme in `%LOCALAPPDATA%` | v2 startet nicht | Früh mit der IT klären; Signatur mit Firmenzertifikat ermöglicht eine Herausgeber-Regel |
| Edge-Richtlinien der Firma überschreiben die Start-Flags | Anmeldung funktioniert anders als erwartet | In Change 2 auf einem Firmen-Client testen |
| Sichtbares Edge-Fenster (Windows-Anmeldung braucht es) | Fenster stört im Alltag | Fenster minimiert starten; Headless-Variante als Spike prüfen |
| Update beendet laufende Adapter | Clients verlieren einmal die Verbindung | Warnung vor dem Update (Spec windows-packaging) |
| Grenzwerte (200 000 Zeichen, 2/5/10 MB, 60 s, 7 Tage) | Sind Vorschlagswerte | In config.json einstellbar, nach Change 2 mit echten Seiten prüfen |
| Produktgrenze | Zwei Tray-Icons neben AzDO MCP | Entscheiden: getrennt lassen (dieser Entwurf) oder später ein gemeinsamer Manager für beide Server |
| WSL2-Zugriff | OpenCode in WSL startet die Windows-exe über `/mnt/c/...` | Pfad im Fenster MCP-Clients anzeigen, in der Abnahme testen |

## Einstieg

Repo: [trosinde/intranet\_scrapper-mcp](https://github.com/trosinde/intranet_scrapper-mcp). Zugriff für Claude Code über einen Deploy Key mit Schreibrecht. Dann die Ordner `openspec/specs/` und `openspec/changes/` aus den Blöcken oben anlegen, dann:

```bash
npm install -g @fission-ai/openspec@latest
openspec init --tools claude,github-copilot   # keeps existing files
openspec validate --all
openspec list
# start implementing:
/opsx:apply add-core-and-adapter
```

Nach jedem fertigen Change: `openspec archive <change>`, damit die Deltas in `openspec/specs/` landen.

**Quellen:** [OpenSpec Getting Started](https://openspec.dev/docs/getting-started) · [OpenSpec Customization](https://openspec.dev/docs/customization) · [Velopack Installer](https://docs.velopack.io/packaging/installer) · Code-Stand v1: `mcp_intranet_scrapping.zip` vom 11.11.2026
