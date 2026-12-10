# Sites and approvals

## Modes

| Mode | What happens |
|---|---|
| Allowed | The page is read at once. |
| Ask | A dialog (and a toast) asks you. Nothing is requested from the site before you answer. No answer within 120 s denies. |
| Blocked | The call fails and names the rule. The site is never contacted. |

## Rules

A rule is `host[:port][/path]`. `*.example.local` covers every subdomain of `example.local` but not `example.local`
itself. A path such as `wiki.example.local/display/HR` covers that path and everything below it.

The **most specific rule wins**, the order of the list does not matter: an exact host beats a wildcard, a longer
path beats a shorter one. So `wiki.example.local` Allowed plus `wiki.example.local/display/HR` Blocked lets an AI read
the wiki except the HR space.

Sites without a rule get the **default**: Ask (or Blocked, if you choose so). Some addresses are always blocked:
`localhost`, `127.x`, `169.254.x`, `file:` and addresses with a user name or password.

## Decide from the log

Every page an AI client opens appears in **Log** with the rule that decided and the mode that would apply now. Click
**Set rule** on a row, choose the scope – page, path, site or domain – and the mode. The rule applies to the next call
of every client.

Sites that were only decided by the default appear on **Sites** under **New sites**. One click on Allow, Ask or Block
creates a rule for the whole site.

## The approval dialog

| Button | Effect |
|---|---|
| Allow once | This call (and the waiting calls of the same site) runs; no rule is saved. |
| Deny | The call fails with “Denied by the user”. |
| Always allow / Always block | Saves a rule for the scope chosen under “Remember for”. |
| Allow for this session | Allows the site until the manager restarts; not saved. |
