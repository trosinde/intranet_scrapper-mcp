# Tasks

## 1. Updates

- [x] 1.1 `UpdatePolicy` (interval, prerelease rule) in Core, test first. Verify: `UpdatePolicyTests`
- [x] 1.2 `UpdateService` and `UpdateCheck` in the Manager, registered in `ManagerHost` (D2). Verify: CI build
- [x] 1.3 Footer: update state and **Install update** with a yes/no question; Edge closed before the swap (D3). Verify: CI build, owner check
- [x] 1.4 Manual and decision 0013. Verify: manual HTML in CI

## 2. Check

- [x] 2.1 `openspec validate --all --strict`
- [ ] 2.2 Owner check on Windows: install release N, publish N+1, the footer offers it, after confirming the Manager restarts in the tray as N+1
