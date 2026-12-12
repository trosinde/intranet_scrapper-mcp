# UI proposal → WPF views

Source: design canvas "Intranet MCP Manager – UI-Proposal" (https://claude.ai/artifact/1uwL926XoB5RZ2HKxwdadq),
copied on 2026-12-10 (artboards as `*.dc.html`, layout in `canvas.json`). Unlike the older proposals of the other MCP
servers the artboards already carry the **English** app texts. Names, hosts and numbers are placeholders
(`*.example.local`). The canvas stays the source of truth; a change to it comes in as an OpenSpec change and is
copied here again.

| Artboard | Content | Planned WPF view | State |
|---|---|---|---|
| `Main.dc.html` | 1 · Overview (status, new sites banner, most used sites, recent activity, pause) | `Pages/OverviewView.xaml` | done (M4) |
| `Sites.dc.html` | 2 · Sites: default, add rule, test a URL, new sites, rule table with Allowed / Ask / Blocked | `Pages/SitesView.xaml` | done (M4) |
| `Log.dc.html` | 3 · Log with "Decided by", "Now" and "Set rule" (scope page / path / site / domain) | `Pages/LogView.xaml` | done (M4) |
| `Approval.dc.html` | 4 · Approval dialog (allow once, deny, remember scope, session) and toast | `Approvals/ApprovalWindow.xaml`, `Approvals/ToastNotifier.cs` | done (M4) |
| `Browser.dc.html` | 5 · Browser: Edge status, sign-in, Windows sign-in hosts, limits, clear profile | `Pages/BrowserView.xaml` | done (M4) |
| `Tray.dc.html` | 6 · Tray menu and the three icon states | `Tray/TrayMenuWindow.xaml` | done (M4) |
| `Icon.dc.html` | 7 · App icon at all sizes | `Assets/*.ico` from `icon/` | done (files) |
| `ClientsTools.dc.html` | 8 · Connect MCP clients: one card per tool with CLI \| Desktop toggle, folded setup prompt; derived from AzDO MCP (https://claude.ai/artifact/BD5muYNthi2RCYJVHckm5G) | `Pages/ClientsView.xaml` | done (change `unify-client-setup`) |

Pages Tools and Settings follow AzDO MCP and Outlook MCP and are not drawn again.

## Allowed / Ask / Blocked

| Mode | Colour | Effect |
|---|---|---|
| Allowed | green `#107C10` | page is read at once |
| Ask | yellow `#F7D44A` | dialog and toast; nothing is requested before the answer; timeout denies |
| Blocked | red `#C42B1C` | call fails with the deciding rule; the hop is never requested |

Where a rule comes from is kept as `source`: `manual` (Sites page), `log` (Set rule), `dialog` (Always allow/block),
`new sites` (one-click decision).

## Icon

`icon/app.svg` (≥ 48 px) and `icon/app-small.svg` (≤ 32 px) are the masters; `app.ico` (16–256 px) and
`tray-ready.ico`, `tray-attention.ico`, `tray-error.ico` (16–32 px, status dot bottom right) are generated from them.
