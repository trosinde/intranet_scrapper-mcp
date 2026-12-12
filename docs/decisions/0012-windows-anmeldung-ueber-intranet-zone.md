# 0012 – Windows-Anmeldung über die Intranet-Zone

**Status:** entschieden (2026-12-12, Owner, Change `windows-sign-in-from-site-rules`)

Welche Sites die Windows-Anmeldung (Kerberos/NTLM) bekommen, bestimmt die Intranet-Zone von Windows. Der Manager baut
keine eigene Liste. Der Test auf dem Firmenlaptop zeigte: On-Prem und SharePoint Online melden sich so schon unsichtbar
und mit leerem Profil an.

- **«Windows sign-in for» bleibt, standardmässig leer.** Die Liste geht als `--auth-server-allowlist` an Edge und
  **ersetzt** die Zone, statt sie zu ergänzen. Die Browser-Seite warnt davor.
- **`SIGN_IN_NEEDED` statt `NAVIGATION_FAILED`**, wenn Edge die Windows-Anmeldung zurückhält
  (`ERR_INVALID_AUTH_CREDENTIALS`). Der Text nennt die Einstellung. Kein gelbes Tray und kein Toast, weil das sichtbare
  Anmeldefenster hier nicht hilft.
- **«Sign in…» pro Site** auf der Sites-Seite und im Log, für Sites mit eigenem Benutzernamen und Passwort.
- **Edge ohne HTTP/2** (`--disable-http2`). IIS nimmt Kerberos und NTLM nur über HTTP/1.1 an; über HTTP/2 scheiterten
  auf dem Firmenlaptop 13 von 16 Aufrufen einer On-Prem-Site mit `ERR_UNEXPECTED`, ohne HTTP/2 keiner von 10.
- **Keine Kerberos-Delegation**, wie bisher in v2.

Verworfen: Liste aus den Seitenregeln (Intranet-Sites ohne Regel verlören die Anmeldung), Liste aus Regeln plus Zone
(die Zone lässt sich nicht vollständig kopieren), sichtbar-minimierter Start (unsichtbar funktioniert).
