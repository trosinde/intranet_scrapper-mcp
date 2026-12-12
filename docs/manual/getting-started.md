# Getting started

This chapter walks you through the first ten minutes after the [installation](installation.md). The example uses
Claude Code and the wiki `wiki.example.local`; any client and any intranet site work the same way.

## 1. Ask the AI about an intranet page

Give your AI assistant a link and a task, for example:

> Summarize https://wiki.example.local/display/LAB/Home.

The AI calls the tool `intranet_read_page`. The page **MCP clients** in the Manager shows this test question on every side;
if the client does not know the server yet, set it up there first ([MCP clients](manager.md#mcp-clients)).

## 2. Answer the first approval

The site has no rule yet, so by default Intranet MCP asks you first. A dialog appears – and a Windows notification, if
the Manager window is not in front:

![Approval dialog: Claude Code wants to read a page of jira.example.local](images/approval.png)

Nothing has been requested from the site yet. Choose:

- **Allow once** – the AI gets this page; next time you are asked again.
- **Always allow** – the AI may read this site from now on without asking. Under **Remember** choose how far this
  goes: only this page, a part of the site, the whole site or the whole domain.
- **Deny** or **Always block** – the AI gets nothing and is told that you said no.

If you do not answer within 120 seconds, the request is denied.

## 3. Sign in once if a site asks for it

Sites on your company network usually work at once with your Windows sign-in, and on many company computers SharePoint
Online does too. Other sites need one visible sign-in. If the AI reports “Sign-in needed”:

1. Click the tray icon, then **Sign in…**.
2. An Edge window opens. Sign in as usual, including multi-factor authentication.
3. Click **Done** in the Manager. From now on Intranet MCP reads these sites invisibly.

## 4. Decide about new sites

After a few days the Overview shows a hint like **2 new sites – decide**: sites the AI used without a rule. Click
**Open Sites** and choose **Allow**, **Ask** or **Block** for each. See [Sites and approvals](sites-and-approvals.md).

## 5. Check what the AI read

The page **Log** lists every page an AI opened, with time, client, result and the rule that decided. Page content is
never stored – only the address.
