## ADDED Requirements

### Requirement: README pictures
The README SHALL show the overview at the top and the pages Sites and Log and the approval dialog next to the
feature they explain, using the images in `docs/manual/images/` that `screenshots.yml` renders.

#### Scenario: Picture after a UI change
- **WHEN** a pull request changes the look of the Sites page
- **THEN** `screenshots.yml` re-renders `page-sites.png` and the README shows the new picture without a manual step
