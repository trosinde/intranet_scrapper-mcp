# 0003 – Playwright mit dem installierten Edge

**Status:** Vorschlag (Change `rebuild-v2`, Design D2, D3) – Paket `Microsoft.Playwright` braucht die Freigabe

Playwright steuert den installierten Edge (Kanal `msedge`) mit eigenem, dauerhaftem Profil in
`%LOCALAPPDATA%\IntranetMcpData\browser-profile`. Kein Browser-Download. Unsichtbar im Normalbetrieb, sichtbar nur zum
Anmelden. Windows-Anmeldung (Kerberos/NTLM) macht Edge selbst; zusätzliche Hosts über `--auth-server-allowlist`.

Verworfen: WebView2 (braucht Fenster und Message-Loop), Selenium/EdgeDriver (Treiber muss zur Edge-Version passen),
HttpClient mit Windows-Anmeldung (kein JavaScript, scheitert an SharePoint Online und SPAs).
