## 1. Design and decision

- [x] 1.1 Artboard `docs/ui-proposal/ClientsTools.dc.html`, entry in `canvas.json` and the README table
- [x] 1.2 `docs/decisions/0011-client-seite-wie-azdo.md` (German); note in 0007

## 2. Client setup

- [ ] 2.1 `ClientKind.CopilotCli`: config path, entry, command, write, detect, CLI lookup, prompt (D3). Verify: `ClientSetupFamilyTests.Copilot_cli_*`
- [ ] 2.2 OpenCode format 1.x/2.x: detect, write into the detected level, duplicate check, status detail (D4). Verify: `ClientSetupFamilyTests.Opencode_*`
- [ ] 2.3 OpenCode in WSL: path conversion, entry, prompt (D5). Verify: `ClientSetupFamilyTests.Wsl_*`
- [ ] 2.4 Claude Code through the CLI, VS Code workspace file; "Remove" and the moved-folder state removed (D7)
- [ ] 2.5 Prompt texts, targets and test question. Verify: `ClientPromptTests`

## 3. Page

- [ ] 3.1 `ClientsPage` with `ToolCard` and `ClientCard`, OpenCode Desktop side, folded prompt (D1, D2, D6). Verify: `ClientSetupFamilyTests.Page_*`
- [ ] 3.2 `ClientsView.xaml` after the artboard, `ClientsViewModel` with the dialogs. Verify: CI build (Windows), `page-clients.png`
- [ ] 3.3 Overview lists all clients (D8). Verify: `ClientSetupFamilyTests.Overview_*`

## 4. Docs

- [ ] 4.1 Manual: manager, getting-started, installation, troubleshooting; README; `docs/developer.md`. Verify: `ManualTests`
- [ ] 4.2 `CHANGELOG.md` 2.1.0
- [ ] 4.3 `openspec validate --all --strict`
- [ ] 4.4 Screenshots re-rendered by `screenshots.yml` on the pull request; check them

## 5. Owner

- [ ] 5.1 Try Copilot CLI, "Run" for Claude Code and OpenCode 2.x on a real machine
- [ ] 5.2 Review and merge; release tag `v2.1.0`
