#!/usr/bin/env node
// Opens pages in a real Chromium or Chrome window (NOT headless), so that a person can pass an anti-bot test or a 403 page by hand,
// then reads the page. No dependency (Node >= 22: global WebSocket and fetch). Works on Mac and Linux.
//
// Usage: node browser.mjs <command> [arguments] [--profile <folder>] [--port <n>] [--out <file>]
//   open <url>                   starts the window if needed and opens <url> in a tab (reuses a tab already on the same page)
//   read <url>                   opens (or reuses) the tab, waits for the page, writes its text to --out (default: system temp folder)
//   download <url> <file>        saves the file at <url> (a PDF for example) with the cookies of the window, so a page the person
//                                unblocked also gives its PDF; then read it with pdftotext
//   close                        closes the window started by this script
// The window and its profile stay after the script ends: a test passed by the person is kept for the next pages.
// Profile: ~/.cache/scout-navigateur/profil (--profile). Port: 9333 (--port). Browser: CHROME_PATH, else Chromium, else Chrome.
// Window class (Linux): the window is started with --class=claude-bg, so that a window rule of the desktop can keep it out of the way
// (for example KDE Plasma: rule on the window class `claude-bg`, "Minimized: apply initially"). Without such a rule the window
// opens in front of the work of the person. The class does nothing by itself. Mac and Windows: the option is not passed.
//
// Prints one JSON on stdout (contract). `read` success: {ok: true, code: 0, project, result: {url, title,
// http_status, blocked, reason, pdf, chars, output, excerpt}}. A blocked page is a result (blocked: true, reason: anti-bot | 403 |
// too-many-requests), not an error: the caller tells the person, waits for the unblocking, then runs `read` again on the same address
// (the tab is reused, the page is not reloaded).
// Mode d'échec : ouvert. Délai interne : 180 s (code 40).
// Codes : 10 unknown command or option, 11 argument missing, 20 no Chrome or Chromium found, 32 file not written,
// 40 delay, 41 the window did not start, did not answer or the page could not be read.
import { spawn } from 'node:child_process';
import { mkdirSync, writeFileSync } from 'node:fs';
import { createHash } from 'node:crypto';
import { homedir, tmpdir } from 'node:os';
import { dirname, join, resolve } from 'node:path';
// modules communs : copie ./_shared/ à côté du script, faite par script, jamais modifiée à la main ; contract/ et browser/
let contract, findChrome;
try {
  contract = await import(new URL('./_shared/contract/exit_code_contract.mjs', import.meta.url).href);
  ({ findChrome } = await import(new URL('./_shared/browser/find_chrome.mjs', import.meta.url).href));
} catch {
  console.log('{"ok": false, "code": 21, "name": "device-setting-missing", "project": "redlab-toolbox", "message": "module commun introuvable (contrat ou find_chrome.mjs) : copie _shared/ absente", "hint": "mettre le plugin à jour (claude plugin update thinking@redlab-toolbox)"}');
  process.exit(21);
}

const PROJECT = 'redlab-toolbox';
const ERROR_NAMES = { 10: 'usage-unknown-option', 11: 'usage-missing-argument', 20: 'device-tool-missing', 32: 'data-write-failed', 41: 'external-process-failed' };
// Command-line options -> key in `options`.
const OPTIONS = { profile: 'profile', port: 'port', out: 'output' };
const sleep = ms => new Promise(r => setTimeout(r, ms));
const ANTIBOT = /just a moment|checking your browser|verify(ing)? (that )?you are (a )?human|vérifi\w+ (que )?vous (êtes|n'êtes) (pas )?(un )?(robot|humain)|captcha|are you a robot|unusual traffic|attention required|press (&|and) hold|enable javascript and cookies/i;

function fail(message, code, hint) {
  throw Object.assign(new Error(message), { exitCode: code, errorName: ERROR_NAMES[code], hint, retry: false });
}

function parse(argv) {
  const pos = [];
  const options = {};
  for (let i = 0; i < argv.length; i++) {
    const a = argv[i];
    if (!a.startsWith('--')) { pos.push(a); continue; }
    const name = a.slice(2);
    if (!Object.hasOwn(OPTIONS, name)) fail(`option inconnue : ${a}`, 10, 'options permises : --profile, --port, --out');
    if (i + 1 >= argv.length) fail(`valeur manquante pour ${a}`, 11);
    options[OPTIONS[name]] = argv[++i];
  }
  return { pos, options };
}

function connect(url) {
  return new Promise((resolveConnect, rejectConnect) => {
    const ws = new WebSocket(url);
    const pending = new Map();
    let lastId = 0;
    ws.onmessage = event => {
      const msg = JSON.parse(event.data);
      if (msg.id && pending.has(msg.id)) {
        const { ok, ko } = pending.get(msg.id);
        pending.delete(msg.id);
        if (msg.error) ko(new Error(msg.error.message)); else ok(msg.result);
      }
    };
    ws.onerror = () => rejectConnect(new Error('cannot reach the browser over its debugging socket'));
    ws.onopen = () => resolveConnect({
      send: (method, params = {}) => new Promise((ok, ko) => {
        lastId += 1;
        pending.set(lastId, { ok, ko });
        ws.send(JSON.stringify({ id: lastId, method, params }));
      }),
      close: () => ws.close(),
    });
  });
}

async function version(port) {
  try {
    const r = await fetch(`http://127.0.0.1:${port}/json/version`, { signal: AbortSignal.timeout(1500) });
    return r.ok ? await r.json() : null;
  } catch {
    return null;
  }
}

async function ensureWindow(port, profile) {
  if (await version(port)) return { started: false };
  const chrome = findChrome();
  if (!chrome) fail('no Chromium or Chrome found; set CHROME_PATH', 20, 'install Chromium or Chrome, or set CHROME_PATH');
  mkdirSync(profile, { recursive: true });
  // On Linux the window gets the class claude-bg, which a window rule of the desktop can use to start it minimized (see the header).
  const windowClass = process.platform === 'linux' ? ['--class=claude-bg'] : [];
  const child = spawn(chrome, [...windowClass, `--remote-debugging-port=${port}`, `--user-data-dir=${profile}`, '--no-first-run', '--no-default-browser-check', 'about:blank'],
    { detached: true, stdio: 'ignore' });
  child.on('error', () => {});
  child.unref();
  try { writeFileSync(join(dirname(profile), 'browser.pid'), String(child.pid)); } catch { /* the pid file only helps `close` */ }
  for (let waited = 0; waited < 15000; waited += 250) {
    if (await version(port)) return { started: true, browser: chrome, pid: child.pid };
    await sleep(250);
  }
  fail(`the window did not start: ${chrome}`, 41, `another program may use port ${port}: try --port`);
}

async function openTab(port, url) {
  const r = await fetch(`http://127.0.0.1:${port}/json/list`);
  const list = (await r.json()).filter(t => t.type === 'page');
  const sameAs = t => {
    // The query names the page (a search, an article id); only the fragment after # is ignored.
    try { const a = new URL(t.url); const b = new URL(url); return a.origin === b.origin && a.pathname === b.pathname && a.search === b.search; } catch { return false; }
  };
  const found = list.find(sameAs);
  if (found) return { tab: found, reused: true };
  const n = await fetch(`http://127.0.0.1:${port}/json/new?${encodeURI(url)}`, { method: 'PUT' });
  if (!n.ok) fail(`the window refused to open a tab (${n.status})`, 41);
  return { tab: await n.json(), reused: false };
}

async function waitLoaded(cdp, ms) {
  for (let waited = 0; waited < ms; waited += 500) {
    // A new tab starts on about:blank, which is already "complete": wait until it has left it.
    const r = await cdp.send('Runtime.evaluate', { expression: "document.readyState + '|' + location.href", returnByValue: true });
    const [readyState, address] = String(r.result.value).split('|');
    if (readyState === 'complete' && address !== 'about:blank') return address;
    await sleep(500);
  }
  return null;
}

// Runs inside the page.
function inspectPage() {
  const nav = performance.getEntriesByType('navigation')[0];
  return { title: document.title, url: location.href, type: document.contentType, status: (nav && nav.responseStatus) || null,
    text: document.body ? document.body.innerText : '' };
}

function classify(r) {
  // A page the browser could not show: its own error page says "HTTP ERROR 403" for an empty 403 answer.
  if (r.url.startsWith('chrome-error:')) {
    const m = /HTTP ERROR (\d{3})/.exec(r.text);
    if (m && (m[1] === '403' || m[1] === '429')) return { blocked: true, reason: m[1] === '429' ? 'too-many-requests' : '403', status: Number(m[1]) };
    if (m) return { blocked: false, http_error: Number(m[1]) };
    return { blocked: false, network_error: true };
  }
  if (r.type === 'application/pdf') return { blocked: false, pdf: true };
  const head = `${r.title}\n${r.text.slice(0, 1500)}`;
  if (ANTIBOT.test(head)) return { blocked: true, reason: 'anti-bot' };
  if (r.status === 429) return { blocked: true, reason: 'too-many-requests' };
  if (r.status === 403 || /^403\b|forbidden|access denied/i.test(r.title)) return { blocked: true, reason: '403' };
  return { blocked: false };
}

async function inspect(cdp) {
  const r = await cdp.send('Runtime.evaluate', { expression: `(${inspectPage})()`, returnByValue: true });
  if (!r.result || !r.result.value) fail('the page could not be read', 41);
  return r.result.value;
}

async function withTab(options, url, work) {
  const port = Number(options.port || 9333);
  const profile = resolve(options.profile || join(homedir(), '.cache/scout-navigateur/profil'));
  const window = await ensureWindow(port, profile);
  const { tab, reused } = await openTab(port, url);
  const cdp = await connect(tab.webSocketDebuggerUrl).catch(e => fail(e.message, 41));
  try {
    const address = await waitLoaded(cdp, 30000);
    if (!address) fail('the page did not finish loading in 30 s', 41, 'the site may be slow or blocked: try again, or ask the person to look at the window');
    return await work({ cdp, window, reused, port });
  } finally {
    cdp.close();
  }
}

async function main(argv) {
  const { pos, options } = parse(argv);
  const [command, url, file] = pos;
  if (!command) fail('commande manquante', 11, 'open | read | download | close');
  if (!['open', 'read', 'download', 'close'].includes(command)) fail(`commande inconnue : ${command}`, 10, 'open | read | download | close');
  const port = Number(options.port || 9333);

  if (command === 'close') {
    const v = await version(port);
    if (v) {
      const cdp = await connect(v.webSocketDebuggerUrl).catch(e => fail(e.message, 41));
      await cdp.send('Browser.close').catch(() => {});
      cdp.close();
    }
    return contract.ok({ closed: Boolean(v) }, PROJECT);
  }

  if (!url) fail(`${command} demande une adresse`, 11);

  if (command === 'open') {
    return withTab(options, url, async ({ cdp, window, reused }) => {
      const page = await inspect(cdp);
      return contract.ok({ url: page.url, title: page.title, window_started: window.started, tab_reused: reused, ...classify(page) }, PROJECT);
    });
  }

  if (command === 'download') {
    if (!file) fail('download demande une adresse et un fichier', 11);
    return withTab(options, url, async ({ cdp }) => {
      const expression = `fetch(location.href, { credentials: 'include' }).then(r => r.arrayBuffer()).then(b => {
        const a = new Uint8Array(b); let s = ''; for (let i = 0; i < a.length; i += 8192) s += String.fromCharCode(...a.subarray(i, i + 8192)); return btoa(s); })`;
      const r = await cdp.send('Runtime.evaluate', { expression, awaitPromise: true, returnByValue: true });
      if (!r.result || typeof r.result.value !== 'string') fail('the page could not give its file (the page may still be blocked)', 41, 'ask the person to unblock the page, then run again');
      const bytes = Buffer.from(r.result.value, 'base64');
      try { mkdirSync(dirname(resolve(file)), { recursive: true }); writeFileSync(resolve(file), bytes); } catch (e) { fail(`file not written: ${e.message}`, 32); }
      return contract.ok({ file: resolve(file), bytes: bytes.length, pdf: bytes.subarray(0, 5).toString() === '%PDF-' }, PROJECT);
    });
  }

  return withTab(options, url, async ({ cdp, reused }) => {
    let page = await inspect(cdp);
    let state = classify(page);
    // Some tests pass by themselves after a few seconds: look again before calling the page blocked.
    for (let attempt = 0; state.blocked && state.reason === 'anti-bot' && attempt < 4; attempt++) {
      await sleep(2000);
      page = await inspect(cdp);
      state = classify(page);
    }
    const output = resolve(options.output || join(tmpdir(), `scout-page-${createHash('sha1').update(url).digest('hex').slice(0, 10)}.txt`));
    try { mkdirSync(dirname(output), { recursive: true }); writeFileSync(output, page.text); } catch (e) { fail(`file not written: ${e.message}`, 32); }
    return contract.ok({ url: page.url.startsWith('chrome-error:') ? url : page.url, title: page.title, http_status: state.status ?? page.status, ...state, tab_reused: reused,
      chars: page.text.length, output, excerpt: page.text.slice(0, 300) }, PROJECT);
  });
}

process.exit(await contract.run(main, { project: PROJECT, script: 'browser.mjs', mode: 'open', timeout: 180 }));
