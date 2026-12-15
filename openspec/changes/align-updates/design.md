# Design

## D1 Family update standard

1. Source: GitHub releases of the server's own repository, built in; no setup needed (`update.json` may still name
   another feed or turn the check off where the server supports it).
2. Channel: a prerelease installation (version with `-`) also gets prereleases, a regular one only regular releases.
3. Only the installed copy updates itself; portable zip and development builds never check.
4. Check silently at start and every six hours while running; the result shows in the footer of the main window.
5. Never install without a yes/no question that names the new version.
6. Before swapping files, ask running server instances (and product helper processes) to exit, then download,
   apply and restart the Manager minimized in the tray. The AI clients start the server again on their next call.
7. On failure show the reason; the running version stays.

## D2 Port from Outlook MCP

Same architecture as Outlook MCP (manager plus stdio bridge), so the code follows its `UpdateService` and
`UpdateCheck`: Velopack `GithubSource`, states Portable/Checking/UpToDate/Available/Applying/Failed, a background
service that checks on the UI dispatcher every `UpdatePolicy.CheckInterval`. No `update.json`.

## D3 Edge and bridges

Edge is the installed Microsoft Edge outside the install folder, so Velopack would not stop it: `ApplyAsync` disposes
the Playwright browser before `ApplyUpdatesAndRestart`. The bridges run from the install folder and are stopped by
Velopack. The restart passes `--autostart`, which starts the Manager in the tray without a window.
