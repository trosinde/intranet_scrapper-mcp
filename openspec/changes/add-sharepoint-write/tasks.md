# Tasks

## 1. Core (tests first)

- [ ] 1.1 `WriteRootPolicy`: root, one-segment folder, exclude list, `..`/`%`/`\` rejection. Verify: `WriteRootPolicyTests`
- [ ] 1.2 `LinkPolicy`: https prefix list, file name rules, `.url` content. Verify: `LinkPolicyTests`
- [ ] 1.3 `DeletePlanStore`: single use, 10 minute expiry, bound to client and folder, change detection. Verify: `DeletePlanStoreTests`
- [ ] 1.4 Settings `sharepoint.writeRoots[]` with schema and default empty. Verify: `SettingsTests`
- [ ] 1.5 Tool group "SharePoint write" (Ask or Blocked, default Blocked), `tools/list` hides it when blocked. Verify: `ToolPermissionTests`

## 2. Browser

- [ ] 2.1 `IBrowser.SharePointAsync` with `ListFolder`, `RecycleFile`, `UploadTextFile`; fake implementation. Verify: contract tests on the fake
- [ ] 2.2 Playwright implementation (digest, JSON, apostrophe doubling, `GetFolderByServerRelativePath`); check the bootstrap page choice. Verify: `IntranetMcp.Browser` tests and the owner check below
- [ ] 2.3 The navigation of the write operations passes the site rules. Verify: `NavigationGuardTests`

## 3. Tools

- [ ] 3.1 `sharepoint_list`. Verify: `SharePointToolTests`
- [ ] 3.2 `sharepoint_upload_link` incl. "already exists". Verify: `SharePointToolTests`
- [ ] 3.3 `sharepoint_delete` dry run and real call, skipped sub-folders, changed items. Verify: `SharePointDeleteTests`
- [ ] 3.4 Audit fields for write calls. Verify: `AuditLogTests`

## 4. Manager

- [ ] 4.1 Approval dialog: folder and item list for `sharepoint_delete`, link target for upload. Verify: CI build, owner check
- [ ] 4.2 Tools page: group and write roots editor. Verify: CI build, owner check

## 5. Docs and check

- [ ] 5.1 Manual (Tools, Safety), `docs/decisions/0014-sharepoint-schreibzugriff.md` (German), constraint line "Read only" in `openspec/config.yaml`
- [ ] 5.2 `openspec validate --all --strict`
- [ ] 5.3 Owner check on Windows: enable the group, add the root, dry run on `azdo-mcp`, approve, files in the recycle bin, link file present, `opencode` untouched
