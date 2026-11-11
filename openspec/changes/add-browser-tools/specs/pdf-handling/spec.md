# pdf-handling

## ADDED Requirements

### Requirement: Download into the download folder
`intranet_download_pdf(url, fileName?, includeBase64 = false)` SHALL save the file only inside
data\downloads\ and return the file name, size and optional base64 (max 10 MB).
The v1 parameter `savePath` is dropped.

#### Scenario: Path traversal
- **WHEN** `fileName` is `..\..\Startup\x.pdf`
- **THEN** the call fails with "Invalid file name" and nothing is written

#### Scenario: Not a PDF
- **WHEN** the response is not `application/pdf` and does not start with `%PDF`
- **THEN** the file is discarded and the tool returns the actual content type

### Requirement: Text extraction with PdfPig
`intranet_extract_pdf_text(fileName)` SHALL read only files in data\downloads\ and return text
per page, page count and metadata (title, author, created).

#### Scenario: Arbitrary local file
- **WHEN** `fileName` points outside data\downloads\
- **THEN** the call fails and the file is not opened

### Requirement: Cleanup
Files in data\downloads\ older than 7 days SHALL be deleted on manager start.

#### Scenario: Old download
- **WHEN** the manager starts and a file in data\downloads\ is 8 days old
- **THEN** that file is deleted and files younger than 7 days are kept
