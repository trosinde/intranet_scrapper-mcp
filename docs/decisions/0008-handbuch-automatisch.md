# 0008 – Screenshots und Handbuch-PDF ohne Handarbeit

**Status:** entschieden (2026-12-11, Change `automate-manual`)

**Screenshots.** `screenshots.yml` rendert die Bilder in `docs/manual/images/` und committet sie selbst auf den
Branch des Pull Requests, wenn sie sich geändert haben. Der Commit läuft mit dem `GITHUB_TOKEN` als
`github-actions[bot]`. Ein solcher Push startet keine Workflows: der Screenshot-Workflow läuft dadurch nicht in einer
Schleife, aber auch `ci.yml` würde nicht laufen und die Pflicht-Checks des Rulesets fehlten auf dem neuen Commit.
Deshalb startet der Workflow danach `ci.yml` per `workflow_dispatch` auf dem Branch; das ist die dokumentierte
Ausnahme, die der `GITHUB_TOKEN` auslösen darf, und die Checks hängen am neuen Head-Commit.

Verworfen: ein Personal Access Token oder Deploy Key als Secret (langlebiger Schreibzugriff, muss rotiert werden),
eine GitHub App (dasselbe, mehr Einrichtung), CI scheitern lassen, wenn Bilder abweichen (bleibt Handarbeit), ein
eigener Pull Request für die Bilder (doppelte PRs).

Pull Requests aus Forks und Läufe auf `main` committen nicht; die Bilder liegen dann im Artefakt `screenshots`.

**Deterministisch.** Damit nicht jeder Lauf einen Commit erzeugt, nutzt die Fixture eine feste Uhr
(2026-11-12 09:30 UTC), die Edge-Version „Microsoft Edge 140.0.0.0“ und `en-US`. Der Workflow rendert zweimal und
schlägt fehl, wenn sich die Bilder unterscheiden.

**PDF.** `ci.yml` baut das Handbuch bei jedem Push und Pull Request als HTML und PDF (Artefakt `manual-pdf`), damit
es vor dem Release geprüft werden kann. Das Release baut sein PDF weiter selbst, mit der Release-Version.

**Archiv-Reihenfolge.** Die Capability `packaging` entsteht erst mit dem Archiv von `rebuild-v2`. `automate-manual`
wird danach archiviert.
