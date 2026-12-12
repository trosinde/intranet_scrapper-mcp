## Context

`PlaywrightBrowser.LaunchOptions` passes `--auth-server-allowlist` only when `BrowserSettings.WindowsSignInFor` is not
empty (default: empty). Without the flag Edge sends Kerberos/NTLM to the hosts in the Windows intranet zone.

## Spike results (company laptop, 12 Dec 2026)

Domain-joined and Entra-joined, primary refresh token present, none of the checked Edge policies set. On this laptop the
on-prem domain, the SharePoint tenant and `autologon.microsoftazuread-sso.com` are in the intranet zone.

`spikes/windows-sign-in` (deleted after the merge, see the history of PR #16), fresh profile per variant:

| Variant | On-prem site | SharePoint Online |
|---|---|---|
| A headless, no list (v2.1) | signed in | signed in |
| B headless, list = host + Entra host | signed in | signed in |
| C visible minimised, list as B | signed in | signed in |
| D headless, list = host only | – | signed in |

Additional checks, by hand:

| Check | Result |
|---|---|
| On-prem site in the zone, list contains only another host | `ERR_INVALID_AUTH_CREDENTIALS`, 4 of 4 |
| Local `Negotiate` server, host outside the zone, no list | nothing sent, `ERR_INVALID_AUTH_CREDENTIALS` |
| The same, host or `*.example.local` in the list | sign-in sent, 200 |
| The same, another host or a subdomain of a listed host | nothing sent |
| SharePoint Online through the product's adapter, fresh profile | signed in, 9 of 9 |

The on-prem site also failed with `ERR_UNEXPECTED` in calls that should have worked: through the product's adapter only 3
of 16 succeeded. Edge's network log shows the cause (W6). With HTTP/2 off, 10 of 10 succeeded.

## Decisions

### W1 – The intranet zone stays the normal case

The manager builds no list. The company's IT maintains the zone, and it already covers the sites that matter.

Rejected: list from the site rules (first version of this change). The list replaces the zone, so an intranet site
without a rule – default Ask, allowed once – and sign-in servers on the way to a page would lose the Windows sign-in.
Rejected: list from the rules plus the hosts of the zone. The zone also has automatic detection and proxy rules; a copy
would never be complete.

### W2 – `SIGN_IN_NEEDED` when Edge holds the sign-in back

`ERR_INVALID_AUTH_CREDENTIALS` means that Edge has no sign-in it may send. The adapter turns it into `SIGN_IN_NEEDED`
with the text "<site> asks for your Windows sign-in, but Edge does not send it to this site. Check "Windows sign-in for"
on the page Browser of Intranet MCP Manager."

It does not raise the event `SignInNeeded` (yellow tray, toast with "Sign in…"): the visible window would not help,
because Edge keeps what is typed into its sign-in prompt only until it closes.

### W3 – "Windows sign-in for" warns

The field stays for sites outside the zone. The Browser page says that the list replaces the zone and that the other
intranet sites have to be listed too. An existing entry is kept as it is.

### W4 – No delegation

No `--auth-negotiate-delegate-allowlist`, as in v2.1. Reading a page does not need the server to act as the user
elsewhere.

### W5 – "Sign in…" per site

For sites with their own sign-in. Sites page: button in the row, opens `https://<host[:port]><path>/`. Disabled for
wildcard rules (no single host) and for Blocked (calls never reach the site). Log: button next to "Set rule", opens the
address of the selected row without its query string, which the log does not keep. Built-in blocked addresses are never
opened. The cookies stay in the one profile; each site has its own.

Rejected: one profile per site – more disk and processes; cookies per site already separate the sign-ins.

### W6 – HTTP/2 off

IIS accepts Kerberos and NTLM only over HTTP/1.1. Edge opens a second HTTP/2 connection ahead of time and sometimes sends
the ticket there; the server resets the stream with `HTTP_1_1_REQUIRED`, Edge cannot create the ticket again and gives up
with `ERR_UNEXPECTED`. The adapter starts Edge with `--disable-http2`.

Rejected: load the page again after `ERR_UNEXPECTED` – every hop would be checked twice, and a site on Ask would ask
twice.

## Risks

- Without HTTP/2 a page with many files may load more slowly. SharePoint Online stays well within the page timeout.

- A company without a maintained intranet zone has to fill "Windows sign-in for" by hand. The new error text leads there.
