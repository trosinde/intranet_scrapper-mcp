# Proposal

## Why

All MCP servers of the family (AzDO, SonarQube, Dependency-Track, Polarion, ServiceNow, Outlook, Intranet) shall find,
offer and install updates the same way; Polarion MCP sets the form. Intranet MCP uses Velopack only for the setup hooks and has no update check at all: an installation stays on its version until someone runs a newer setup by hand.

## What changes

- The installed Manager checks the GitHub releases of `trosinde/intranet_scrapper-mcp` at start and every six hours and shows the result in the footer.
- **Install update** in the footer asks first; on Yes the Manager closes Edge, installs the update and restarts in the tray (`--autostart`).
- A prerelease installation also follows prereleases (`UpdatePolicy.IncludePrereleases`).
- Portable zip and development builds never check ("Updates: portable version").
- Manual (*Installation*, *Manager*) and decision 0013.

## Impact

- New `src/IntranetMcp.Core/Updates/UpdatePolicy.cs` (test `UpdatePolicyTests`), new `src/IntranetMcp.Manager/Hosting/UpdateService.cs` (`UpdateService`, `UpdateCheck`); `ManagerHost.cs`, `Shell/MainViewModel.cs`, `Shell/MainWindow.xaml`, `docs/manual/installation.md`, `docs/manual/manager.md`, `docs/decisions/0013-update-standard.md`.
- Spec `packaging`: new requirement "Updates".
