# 0004 – Seitenregeln: Allowed / Ask / Blocked pro Site

**Status:** Vorschlag (Change `rebuild-v2`, Design D4–D7)

- Regel = `host[:port][/pfad]`, `*.` nur vorne im Host. Kein Regex.
- Die spezifischste Regel gewinnt (exakter Host vor Wildcard, mehr Host-Teile vor weniger, längerer Pfad vor
  kürzerem, bei Gleichstand die restriktivere). Die Reihenfolge der Liste spielt keine Rolle.
- Standard für Sites ohne Regel: Ask, umstellbar auf Blocked. Allowed als Standard gibt es nicht.
- Fest gesperrt: andere Schemata als http/https, Benutzer/Passwort in der URL, localhost/Loopback, Link-Local
  (169.254.x – Metadaten-Adresse).
- Jeder Navigationsschritt (Redirect) wird vor dem Request geprüft; Anmelde-Hosts dürfen nur Zwischenschritt sein.
- Entscheiden direkt im Log («Set rule» mit Geltungsbereich Seite / Pfad / Site / Domain) und über «New sites».
- Tool-Modus und Site-Modus: der restriktivere gilt.

Verworfen: Regex-Regeln (unlesbar, fehleranfällig), Reihenfolge wie bei einer Firewall (neue Regel am Ende wirkt
unbemerkt nicht), Regeln nur auf der Sites-Seite (Hosts müssten aus dem Log abgeschrieben werden).
