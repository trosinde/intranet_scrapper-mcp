## MODIFIED Requirements

### Requirement: CI checks
`.github/workflows/ci.yml` SHALL run on push to `main`, on pull requests and manually with the jobs
`Build and test (Windows)`, `Browser tests (Windows)`, `OpenSpec validate` and `Core tests (Linux) and licences`,
token permission `contents: read`. Tests of category `Browser` SHALL run only in `Browser tests (Windows)`, against
the Microsoft Edge installed on the runner, without retries; the other jobs SHALL exclude them.

#### Scenario: Failing test
- **WHEN** a pull request makes a Core test fail
- **THEN** `Build and test (Windows)` fails and the pull request cannot be merged

#### Scenario: Failing browser test
- **WHEN** a pull request makes a test of category `Browser` fail
- **THEN** `Browser tests (Windows)` fails, the failed test is shown as an annotation, and the results are kept as
  artifact `browser-test-results`

#### Scenario: Adapter coverage visible
- **WHEN** `Browser tests (Windows)` finishes
- **THEN** the job summary shows the line coverage of `IntranetMcp.Browser` and the Edge version used
