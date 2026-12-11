## MODIFIED Requirements

### Requirement: Manual
The user manual SHALL be Markdown in `docs/manual/`, built to HTML and PDF in CI on every push and pull request and to
PDF in the release, and describe every tool, every page, the site rules and every error code. CI SHALL upload the PDF
as artifact `manual-pdf`.

#### Scenario: Tool without manual entry
- **WHEN** a tool is added without a manual section
- **THEN** the manual completeness test fails

#### Scenario: PDF for review
- **WHEN** a pull request changes a chapter of `docs/manual/`
- **THEN** the run of `Build and test (Windows)` has an artifact `manual-pdf` with the changed chapter

## ADDED Requirements

### Requirement: Manual screenshots
The screenshots in `docs/manual/images/` SHALL be rendered from the real Manager views with placeholder data on a
Windows runner whenever the Manager or the renderer changes, and committed to the pull request branch when they
differ. A run without visible change SHALL NOT commit. Committing SHALL NOT start the screenshot workflow again.

#### Scenario: UI change
- **WHEN** a pull request of this repository changes a label on the page Sites
- **THEN** a commit by the workflow updates `docs/manual/images/page-sites.png` on that branch

#### Scenario: No change
- **WHEN** a pull request changes Manager code without visible effect
- **THEN** the workflow makes no commit

#### Scenario: Pull request from a fork
- **WHEN** the pull request comes from a fork
- **THEN** no commit is made and the images are only uploaded as artifact `screenshots`

### Requirement: Deterministic screenshots
Rendering the screenshots twice from the same commit SHALL produce identical files: time, dates and the Edge version
shown SHALL come from fixed placeholder values, not from the run.

#### Scenario: Two runs
- **WHEN** the screenshot workflow runs twice on the same commit on different days
- **THEN** both runs produce byte-identical images

### Requirement: Checks after a screenshot commit
After a screenshot commit the workflow SHALL start `ci.yml` on the pull request branch, so the required checks report
on the new head commit and the pull request stays mergeable.

#### Scenario: Required checks on the bot commit
- **WHEN** the workflow pushed a screenshot commit
- **THEN** `Build and test (Windows)` and `OpenSpec validate` run on that commit
