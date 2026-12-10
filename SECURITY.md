# Security policy

Please report vulnerabilities confidentially through
[GitHub Security Advisories](https://github.com/trosinde/intranet_scrapper-mcp/security/advisories/new)
(“Report a vulnerability”). Please do not open a public issue.

Do not copy real intranet addresses, page content, names or customer data into the report; placeholders such as
`https://wiki.example.local` are enough.

You will get an answer as soon as the maintainer has reviewed the report.

## Release signature

Releases are signed with the self-signed certificate `CN=Intranet MCP Manager`. The public part is
`build/signing/IntranetMcp.cer`. It is created by `build/Setup-Repository.ps1`.

- SHA-1 thumbprint: BC80E656FEA673188EAB6F6B613EDED9A758FE37
- Valid until: 2029-12-10
