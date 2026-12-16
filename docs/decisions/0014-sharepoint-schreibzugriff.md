# 0014 – SharePoint-Schreibzugriff (Change `add-sharepoint-write`)

Datum: 2026-03-20 · Status: angenommen (Owner-Freigabe im PR)

## Kontext
Der Agent soll SharePoint-Ordner pro MCP-Server aufräumen: Dokumente löschen, einen Link auf das GitHub-Projekt anlegen.
Der Server konnte nur lesen. Spikes gegen den echten Tenant: SharePoint-REST über die angemeldete Edge-Sitzung geht (SSO,
Digest per `contextinfo`), `recycle()` landet im Papierkorb, `.url`-Upload und «existiert schon» (400) funktionieren,
und SharePoint löst `..` im Pfad selbst auf – der Server muss Pfade also selbst prüfen.

## Entscheidung
- Drei neue Tools: `sharepoint_list`, `sharepoint_delete`, `sharepoint_upload_link` (Gruppe «SharePoint write»).
- Feste REST-Aufrufe aus dem Browser, kein freies `execute_js`; der Client nennt nur einen Ordnernamen unter einem
  konfigurierten Schreib-Root (`sharepoint.writeRoots`: Site, Pfad, Ausschlüsse, erlaubte Link-Präfixe).
- Löschen nur in zwei Schritten: Dry-run mit `plan_id` (10 Minuten, einmalig), dann Freigabe im Dialog; Dateien gehen in
  den Papierkorb, Unterordner und seit dem Dry-run geänderte Dateien werden übersprungen.
- Gruppe standardmässig gesperrt, nie «Allowed»; jeder Schreibaufruf fragt einzeln (nur «Allow once» / «Deny»).
  Gesperrte Sites bleiben gesperrt.
- `.url`-Dateien statt Link-Einträge; alle direkten Unterordner ausser der Ausschlussliste (`opencode`).
- Audit: Pfad des Ordners, keine Dateinamen oder Link-URLs.

## Folgen
Neue Server-Ordner brauchen keine Änderung. Ein Owner-Check unter Windows (Dry-run, Freigabe, Papierkorb, Link) ist
Teil der Abnahme.
