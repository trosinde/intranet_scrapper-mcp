# Contributing

Thanks for your interest! This project has a single maintainer (@trosinde).
Contributions are welcome as pull requests. Only the maintainer can push to `main` and merge.

By contributing you agree that your contribution is licensed under the project's [MIT license](LICENSE).

## How to

1. Fork the repository and create a branch from `main`.
2. Make your change and add or adjust tests for it. If behaviour changes, read and update the spec under
   `openspec/` first.
3. Run the tests locally (.NET SDK as in `global.json`):
   `dotnet test --solution IntranetMcp.slnx -c Release --filter-not-trait "Category=Browser"`
4. Check the specs: `openspec validate --all --strict`
5. Open a pull request against `main`.

No real intranet addresses, page content, names, customer data or secrets in code, tests, docs or commits. Use
placeholders such as `https://wiki.example.local` and “Max Muster”. Tests run against the fake browser; tests with
the category `Browser` need a real Microsoft Edge and run only locally.

## What happens next

- If your change touches the Manager, the workflow `Screenshots` may push a commit "Manual: update screenshots" to
  your branch. Run `git pull` before you push again. Pull requests from forks get no commit; the maintainer takes
  the images from the artifact.
- CI runs automatically for your pull request. For brand-new GitHub accounts the maintainer has to
  approve the first run.
- The pull request is **reviewed only once all required checks are green**
  (`Build and test (Windows)` and `OpenSpec validate`). If a check fails, fix it with another push to
  the same branch.
- The maintainer decides whether and when to merge. Pull requests are squash-merged.

## Reporting vulnerabilities

Please do not open public issues for vulnerabilities. See [SECURITY.md](SECURITY.md).
