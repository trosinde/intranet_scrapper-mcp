# page-extraction

## ADDED Requirements

### Requirement: Render options
All page tools SHALL accept `waitStrategy` (dom-stable | networkidle | load | domcontentloaded,
default dom-stable), `settleMs` (default 1500), `autoScroll` (default true) and a hard
upper bound of 30 s per call unless `timeout` is given (max 120 s).

#### Scenario: Defaults applied
- **WHEN** a page tool is called with only `url`
- **THEN** it waits with dom-stable, settleMs 1500 and autoScroll true, and gives up after 30 s

### Requirement: Tools
The system SHALL provide, with v1 names and parameters:
- `intranet_fetch_page(url, waitForSelector?, timeout?)` → HTML
- `intranet_extract_text(url, selector?, format = plain | markdown | html,
  includeFrames = true, readabilityMode = false)` → text from all same-origin frames
- `intranet_extract_images(url, selector?, downloadImages = false)` → URL, alt, size, optional base64
- `intranet_screenshot(url, fullPage = false, format = png | jpeg)` → base64 image

#### Scenario: SharePoint page with lazy web parts
- **WHEN** `intranet_extract_text` is called with format markdown on a SharePoint Modern page
- **THEN** the text includes content of lazy-loaded web parts and same-origin iframes

#### Scenario: Selector not found
- **WHEN** `waitForSelector` does not appear within the timeout
- **THEN** the tool returns an error naming the selector and the elapsed time

### Requirement: Size limits
Responses SHALL be capped (text 200 000 characters, each image 2 MB, screenshot 5 MB);
a capped response says that and by how much.

#### Scenario: Text over the limit
- **WHEN** a page yields 250 000 characters of text
- **THEN** the tool returns the first 200 000 characters and states that 50 000 characters were cut
