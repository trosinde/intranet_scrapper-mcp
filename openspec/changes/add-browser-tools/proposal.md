## Why
The browser part is the core value of v1 and must work the same before any UI is built.

## What Changes
- IntranetMcp.Browser with Playwright session, render pipeline, extractors
- IntranetMcp.Manager as headless host (pipe server + browser), UI follows in change 4
- PDF handling with PdfPig in data\downloads\

## Impact
Specs: browser-session, page-extraction, pdf-handling. Changed: savePath/filePath replaced by fileName;
no playwright install; Edge auth flags from allowlist. Dropped: iText7.
