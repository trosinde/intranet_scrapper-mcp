// Spike for OpenSpec change windows-sign-in-from-site-rules (design W5, W6, risk "company policy").
// Answers on the owner's company laptop, without changing the product:
//   S1  Does Edge send the Windows sign-in to a host that is NOT in the intranet zone once it is in
//       --auth-server-allowlist, headless?                      (on-prem URL, variants A vs B)
//   S2  Does SharePoint Online sign in silently, headless, with a fresh profile?   (variants B, D)
//   S3  Is autologon.microsoftazuread-sso.com needed for that?                     (B vs D)
//   S4  If headless fails: does a visible, minimised window help?                  (variant C)
//   S5  Does a company Edge policy fix the allowlist (would override the flag)?   (registry)
//   S6  Which Windows sign-in path applies: domain-joined, Entra-joined, PRT?      (dsregcmd)
//   S7  How long does a browser start take (cost of the restart in design W3)?     (timing)
// Every variant uses a fresh, temporary profile, so no cookie from an earlier sign-in helps.
// Nothing of the page content is printed or stored. Hosts appear only in the console; results.json
// names the URLs url1, url2, ... so it can be pasted into the pull request.
//
// Usage (Windows, Edge installed, company network or VPN):
//   npm install
//   node spike.mjs --onprem https://wiki.example.local/ --spo https://contoso.sharepoint.com/sites/Lab [--url <more>]
// Optional: --timeout 30 (seconds per page), --channel msedge, --keep-profiles

import { chromium } from 'playwright-core';
import { execFileSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';

const ENTRA_SSO = 'autologon.microsoftazuread-sso.com';
const LOGIN_HOSTS = ['login.microsoftonline.com', 'login.windows.net', 'login.live.com', 'login.microsoft.com', ENTRA_SSO];

function parseArgs(argv) {
  const a = { urls: [], timeout: 30, channel: 'msedge', keep: false };
  for (let i = 0; i < argv.length; i++) {
    const k = argv[i], v = argv[i + 1];
    if (k === '--onprem') { a.urls.push({ kind: 'onprem', url: v }); i++; }
    else if (k === '--spo') { a.urls.push({ kind: 'spo', url: v }); i++; }
    else if (k === '--url') { a.urls.push({ kind: 'other', url: v }); i++; }
    else if (k === '--timeout') { a.timeout = Number(v); i++; }
    else if (k === '--channel') { a.channel = v; i++; }
    else if (k === '--keep-profiles') { a.keep = true; }
    else { throw new Error(`Unknown argument ${k}`); }
  }
  if (a.urls.length === 0) throw new Error('Give at least one --onprem, --spo or --url.');
  return a;
}

// Variants. A = v2.1 today. B = the change. C = the change, visible and minimised. D = B without the Entra host.
function variants(host, kind) {
  const list = [
    { id: 'A', label: 'headless, no allowlist (v2.1 today)', headless: true, allow: [] },
    { id: 'B', label: 'headless, allowlist = host + Entra host (the change)', headless: true, allow: [host, ENTRA_SSO] },
    { id: 'C', label: 'visible minimised, allowlist = host + Entra host', headless: false, allow: [host, ENTRA_SSO] },
  ];
  if (kind === 'spo') list.push({ id: 'D', label: 'headless, allowlist = host only (no Entra host)', headless: true, allow: [host] });
  return list;
}

const strip = (u) => { try { const x = new URL(u); return `${x.protocol}//${x.host}${x.pathname}`; } catch { return String(u); } };
const hostOf = (u) => { try { return new URL(u).hostname.toLowerCase(); } catch { return ''; } };

async function runVariant(args, target, v) {
  const profile = mkdtempSync(join(tmpdir(), `spike-signin-${v.id}-`));
  const launchArgs = [];
  if (v.allow.length) launchArgs.push(`--auth-server-allowlist=${v.allow.join(',')}`);
  if (!v.headless) launchArgs.push('--start-minimized', '--window-position=-32000,-32000');
  const hops = [];
  const r = { variant: v.id, label: v.label, ok: false, outcome: '', status: null, hops: 0, finalOnLoginHost: false,
              passwordField: false, launchMs: 0, loadMs: 0, error: null };
  let ctx;
  try {
    const t0 = Date.now();
    ctx = await chromium.launchPersistentContext(profile, { channel: args.channel, headless: v.headless, args: launchArgs,
      serviceWorkers: 'block', acceptDownloads: false, viewport: { width: 1280, height: 900 } });
    r.launchMs = Date.now() - t0;
    const page = ctx.pages()[0] ?? await ctx.newPage();
    page.on('framenavigated', (f) => { if (f === page.mainFrame()) hops.push(f.url()); });
    const t1 = Date.now();
    const resp = await page.goto(target.url, { waitUntil: 'load', timeout: args.timeout * 1000 });
    // Let client-side redirects (Entra) settle.
    await page.waitForLoadState('networkidle', { timeout: Math.min(10000, args.timeout * 1000) }).catch(() => {});
    r.loadMs = Date.now() - t1;
    r.status = resp ? resp.status() : null;
    const finalUrl = page.url();
    r.hops = hops.length;
    r.finalOnLoginHost = LOGIN_HOSTS.some((h) => hostOf(finalUrl) === h || hostOf(finalUrl).endsWith('.' + h));
    r.passwordField = (await page.locator('input[type=password]').count()) > 0;
    r.finalHostIsTarget = hostOf(finalUrl) === hostOf(target.url);
    r.ok = r.finalHostIsTarget && !r.finalOnLoginHost && !r.passwordField && (r.status === null || r.status < 400);
    r.outcome = r.ok ? 'SIGNED IN, content reached' :
      r.finalOnLoginHost || r.passwordField ? 'STOPPED at a sign-in page' :
      r.status === 401 ? 'HTTP 401 (Windows sign-in not sent or refused)' : `not reached (status ${r.status})`;
    r._console = { final: strip(finalUrl), hops: hops.map(strip) };
  } catch (e) {
    // Playwright puts the URL into the message; results.json must not contain hosts.
    r.error = (String(e.message).match(/net::ERR_[A-Z_]+/) ?? [e.name])[0];
    r.outcome = `ERROR: ${r.error}`;
  } finally {
    if (ctx) await ctx.close().catch(() => {});
    if (!args.keep) rmSync(profile, { recursive: true, force: true });
  }
  return r;
}

function edgePolicies() {
  const out = {};
  for (const root of ['HKLM', 'HKCU']) {
    for (const name of ['AuthServerAllowlist', 'AuthNegotiateDelegateAllowlist', 'BrowserSignin', 'ConfigureOnPremisesAccountAutoSignIn']) {
      try {
        const s = execFileSync('reg', ['query', `${root}\\SOFTWARE\\Policies\\Microsoft\\Edge`, '/v', name], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] });
        const m = s.match(new RegExp(`${name}\\s+REG_\\w+\\s+(.*)`));
        out[`${root}:${name}`] = m ? m[1].trim() : 'set';
      } catch { /* not set */ }
    }
  }
  return out;
}

function joinState() {
  // Only yes/no fields; no tenant or device ids.
  try {
    const s = execFileSync('dsregcmd', ['/status'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] });
    const pick = (k) => (s.match(new RegExp(`\\b${k}\\s*:\\s*(YES|NO)`)) ?? [])[1] ?? '?';
    return { AzureAdJoined: pick('AzureAdJoined'), DomainJoined: pick('DomainJoined'), AzureAdPrt: pick('AzureAdPrt'), WorkplaceJoined: pick('WorkplaceJoined') };
  } catch { return { error: 'dsregcmd not available' }; }
}

const args = parseArgs(process.argv.slice(2));
const result = { when: new Date().toISOString(), channel: args.channel, joinState: joinState(), edgePolicies: edgePolicies(), urls: [] };
console.log('Join state:', result.joinState);
console.log('Edge policies:', Object.keys(result.edgePolicies).length ? result.edgePolicies : 'none of the checked ones set');

let n = 0;
for (const target of args.urls) {
  n++;
  const label = `url${n} (${target.kind})`;
  const host = hostOf(target.url);
  console.log(`\n== ${label}: ${strip(target.url)}`);
  const entry = { label, kind: target.kind, variants: [] };
  for (const v of variants(host, target.kind)) {
    const r = await runVariant(args, target, v);
    console.log(`  ${v.id} ${v.label}\n     -> ${r.outcome}  [launch ${r.launchMs} ms, load ${r.loadMs} ms, hops ${r.hops}]` +
      (r._console ? `\n     final ${r._console.final}` : ''));
    delete r._console;
    entry.variants.push(r);
  }
  result.urls.push(entry);
}

writeFileSync('results.json', JSON.stringify(result, null, 2));
console.log('\nresults.json written (URLs as url1, url2, ...; no hosts, no content). Paste it into pull request #16.');
