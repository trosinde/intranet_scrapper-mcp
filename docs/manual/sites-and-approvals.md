# Sites and approvals

Every page an AI wants to read is checked against your site rules **before** anything is requested from the site. This
also applies to every redirect: if `wiki.example.local` forwards to another site, that site is checked as well.

## Modes

| Mode | What happens |
|---|---|
| **Allowed** | The page is read at once. |
| **Ask** | The [approval dialog](#the-approval-dialog) asks you. Nothing is requested from the site before you answer. No answer within 120 s denies. |
| **Blocked** | The call fails and names the rule. The site is never contacted. |

## Rules

A rule is a site, optionally with a path:

| Rule | Covers |
|---|---|
| `wiki.example.local` | Every page of this site |
| `wiki.example.local/display/HR` | This path and everything below it, for example `/display/HR/Salaries` |
| `*.example.local` | Every subdomain, for example `wiki.example.local` and `jira.example.local` – but not `example.local` itself |
| `wiki.example.local:8443` | Only this port of the site |

The **most specific rule wins**; the order of the list does not matter. An exact site beats a wildcard, a longer path
beats a shorter one. Example:

| Rule | Mode |
|---|---|
| `wiki.example.local` | Allowed |
| `wiki.example.local/display/HR` | Blocked |

The AI may read the whole wiki except the HR space. Use **Test a URL** on the page **Sites** to check which rule
decides an address.

Sites without a rule get the **default** (**Sites without a rule** on the page Sites): **Ask** or **Blocked**.

Some addresses are always blocked and cannot be allowed: `localhost` and other addresses of your own computer
(`127.x`, `::1`), link-local addresses (`169.254.x`), everything other than `http` and `https` (for example `file:`)
and addresses with a user name or password in them.

## Tool and site together

The page **Tools** sets a mode per tool as well. If tool and site disagree, the stricter mode wins:

| Tool | Site | Result |
|---|---|---|
| Allowed | Allowed | Read at once |
| Ask | Allowed | Asks |
| Allowed | Ask | Asks |
| any | Blocked | Blocked |
| Blocked | any | The AI does not see the tool at all |

## The approval dialog

![Approval dialog for two pages of jira.example.local](images/approval.png)

The dialog shows which client wants to use which tool, the address with the site in bold, where a redirect came from,
and which rule (or the default) asks. If the Manager window is not in front, a Windows notification with **Allow
once**, **Deny** and **Open** appears as well; answering one closes both.

| Button | Effect |
|---|---|
| **Allow once** | This call runs; no rule is saved. The log shows **approved**. |
| **Deny** | The call fails with “Denied by the user”. Nothing was opened. |
| **Allow for this session** | Allows the site until the Manager quits; nothing is saved. Revoke it on the page **Tools**. |
| **Remember** + **Always allow** | Saves an Allowed rule for the scope chosen under **Remember** and runs the call |
| **Remember** + **Always block** | Saves a Blocked rule for that scope; the call fails with “Denied by the user” |

**Remember** offers the scopes from narrow to wide: this page, each parent path, the site, the parent domain (for
example `*.example.local`).

If the AI asks for several pages of the same site at once, one dialog shows them all (“2 pages”). **Allow once** and
**Deny** answer all of them; a remembered rule answers every waiting call it covers.

The line at the bottom counts down the time left. Change the timeout on the page **Tools** (10–3600 s).

## Decide from the log

Every call appears on the page **Log** with the rule that decided then and the mode that would apply **now**. Select a
row, choose the scope – page, path, site or domain – and the mode next to **Set rule**, then click **Set rule**. With
several rows selected, the rule is set for each of their sites. The rule applies to the next call of every client.

## New sites

Sites that were only decided by the default appear on the page **Sites** under **New sites**, with the number of calls
and the last call. One click on **Allow**, **Ask** or **Block** creates a rule for the whole site; **Dismiss** hides
the entry. The Overview and the tray menu show how many new sites wait for a decision.

## Pause access

**Pause access** in the tray menu or on the Overview stops every AI access at once. Calls fail with “Paused by the
user” and no page is opened, until you click **Resume access**. Use it when you work on something confidential.
