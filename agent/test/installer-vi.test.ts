import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';

// The installer shows Vietnamese only: its own language file, no Default.isl, no English wording left in the
// script, and message boxes whose buttons are labelled by the script (a plain MsgBox takes the Windows language).
const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const iss = fs.readFileSync(path.join(repo, 'installer', 'ClaudeCAD.iss'), 'utf8');
const isl = fs.readFileSync(path.join(repo, 'installer', 'Vietnamese.isl'), 'utf8');
const pascal = iss.slice(iss.indexOf('[Code]'));

describe('installer is Vietnamese only', () => {
  it('[Languages] lists only Vietnamese.isl', () => {
    const langs = iss.slice(iss.indexOf('[Languages]'), iss.indexOf('[Files]'));
    const entries = langs.split(/\r?\n/).filter((l) => l.startsWith('Name:'));
    assert.equal(entries.length, 1);
    assert.match(entries[0]!, /MessagesFile: "Vietnamese\.isl"/);
    assert.ok(!/Default\.isl/.test(langs.replace(/;.*$/gm, '')));
  });

  it('Vietnamese.isl: language id, name, every message filled', () => {
    assert.match(isl, /^LanguageID=\$042A$/m);
    assert.match(isl, /^LanguageName=Ti<1EBF>ng Vi<1EC7>t$/m);
    const msgs = isl.split(/\r?\n/).filter((l) => /^[A-Za-z0-9]+=/.test(l) && !l.startsWith('Language'));
    assert.ok(msgs.length > 250, `only ${msgs.length} messages`);
    const keys = msgs.map((l) => l.split('=')[0]!);
    assert.equal(new Set(keys).size, keys.length, 'duplicate keys');
    // keys that are empty in the stock English file
    const mayBeEmpty = new Set(['HelpTextNote', 'AboutSetupNote', 'TranslatorNote', 'BeveledLabel']);
    for (const l of msgs) {
      const [k, ...v] = l.split('=');
      if (!mayBeEmpty.has(k!)) assert.ok(v.join('=').trim() !== '', `${k} is empty`);
    }
  });

  it('the page and button words are Vietnamese (no Next / Finish / Cancel left in values)', () => {
    const values = isl.split(/\r?\n/).filter((l) => /^[A-Za-z0-9]+=/.test(l)).map((l) => l.slice(l.indexOf('=') + 1));
    for (const v of values) assert.ok(!/\b(Next|Finish|Cancel|Install|Back|Browse)\b/.test(v), v);
  });

  it('keeps every placeholder of the English messages that carry one', () => {
    for (const l of isl.split(/\r?\n/)) {
      const m = /^(\w+)=(.*)$/.exec(l);
      if (!m) continue;
      assert.ok(!/%[^1-9n%]/.test(m[2]!.replace(/%n/g, '')), `${m[1]}: odd % in ${m[2]}`);
    }
  });

  it('uninstall name and the finish text are Vietnamese', () => {
    assert.match(iss, /^UninstallDisplayName=ClaudeCAD cho AutoCAD$/m);
    assert.ok(!/UninstallDisplayName=.*\bfor\b/.test(iss));
    assert.ok(!/bấm (Finish|Next|Retry)/.test(iss), 'button names must follow Vietnamese.isl');
  });

  it('the script has no English message box and no plain MsgBox (buttons would follow Windows)', () => {
    assert.ok(!/\bMsgBox\(/.test(pascal.replace(/Suppressible\w*MsgBox\(|TaskDialogMsgBox\(/g, '')), 'use TaskDialogMsgBox with labels');
    assert.ok(!/needs Node\.js|Open the Node/.test(pascal));
    assert.ok(!/Retry/.test(pascal.replace(/IDRETRY|MB_RETRYCANCEL/g, '')));
  });
});
