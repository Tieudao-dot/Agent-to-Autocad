import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';

// The installer's "AutoCAD is open" handling only runs on Windows (CI compiles it, a real machine runs it:
// docs/test-log.md I-7 … I-11). These checks keep its safety rules from being lost in an edit.
const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const iss = fs.readFileSync(path.join(repo, 'installer', 'ClaudeCAD.iss'), 'utf8');
const ps1 = fs.readFileSync(path.join(repo, 'installer', 'acad-check.ps1'), 'utf8');
const block = (name: string) => {
  const start = iss.indexOf(name);
  assert.ok(start >= 0, `${name} is in ClaudeCAD.iss`);
  return iss.slice(start, iss.indexOf('\nend;', start));
};

describe('installer: AutoCAD open during an upgrade', () => {
  it('ships the helper with the installer but never installs it', () => {
    assert.match(iss, /^Source: "acad-check\.ps1"; Flags: dontcopy$/m);
    assert.match(iss, /ExtractTemporaryFile\('acad-check\.ps1'\)/);
  });

  it('the helper is plain ASCII (Windows PowerShell 5.1 reads a file without BOM as ANSI)', () => {
    assert.doesNotMatch(ps1, /[^\x00-\x7f]/);
  });

  it('blocks only on AutoCAD of this Windows user or on a plugin dll held open', () => {
    assert.match(block('function AcadBlocks'), /AcadMine\.Count > 0\) or \(AcadLocked\.Count > 0\)/);
    assert.match(ps1, /\$lines\.Add\("L\|\$\(\$f\.FullName\)"\)/);
    assert.match(ps1, /\[IO\.FileShare\]::None/);
  });

  it('waits for AutoCAD to finish closing before asking, and again on retry', () => {
    const prep = block('function PrepareToInstall');
    assert.match(prep, /WaitForAcad\(30,/);
    assert.match(prep, /IDNO: WaitForAcad\(30,/);
    assert.match(block('function WaitForAcad'), /Đang chờ AutoCAD đóng…/);
  });

  it('offers to close AutoCAD, in Vietnamese, with a retry and a cancel', () => {
    assert.match(block('function PrepareToInstall'), /\['Đóng AutoCAD giúp tôi', 'Thử lại', 'Hủy'\]/);
  });

  it('closes gently first and stops AutoCAD only after a second, explicit yes', () => {
    const close = block('procedure CloseAcadForUser');
    const gentle = close.indexOf("AcadCheckRun('close'");
    const ask = close.indexOf("'Buộc dừng AutoCAD'");
    const kill = close.indexOf("AcadCheckRun('kill'");
    assert.ok(gentle > 0 && ask > gentle && kill > ask, 'close → ask → kill');
    assert.match(close, /= IDYES then\s+begin\s+Log\('acad check: user chose to stop AutoCAD/);
  });

  it('the helper only touches acad.exe of the user running the installer', () => {
    assert.match(ps1, /if \(\$p\.Name -ne 'acad\.exe' -or -not \(Is-Mine \$p \$owner\)\) \{ \$lines\.Add\("C\|\$id\|skipped"\); continue \}/);
    assert.ok(ps1.indexOf('skipped') < ps1.indexOf('Stop-Process'), 'owner check before stopping');
  });

  it('a silent install never shows a box and never closes AutoCAD', () => {
    const prep = block('function PrepareToInstall');
    const silent = prep.indexOf('if WizardSilent then');
    assert.ok(silent > 0 && silent < prep.indexOf('TaskDialogMsgBox'), 'silent check comes before any box');
    assert.ok(silent < prep.indexOf('CloseAcadForUser'));
  });

  it('logs what it saw: pid, owner, session, path, waiting time, the answer', () => {
    assert.match(iss, /Log\('acad check:   this user: '/);
    assert.match(iss, /Log\('acad check:   other user \(does not block\): '/);
    assert.match(iss, /Log\('acad check: AutoCAD closed after '/);
    assert.match(iss, /Log\('upgrade: answer '/);
    assert.match(ps1, /'P\|\{0\}\|\{1\}\|\{2\}\|\{3\}\|\{4\}' -f \$p\.ProcessId, \$mine, \$owner, \$p\.SessionId, \$path/);
  });
});

describe('installer script: preprocessor', () => {
  it('no code line starts with #: ISPP reads it as a directive and the compile aborts', () => {
    const code = iss.slice(iss.indexOf('[Code]'));
    const bad = code.split(/\r?\n/).map((l, i) => ({ l, i })).filter(({ l }) => /^\s*#(?!(if|ifdef|ifndef|else|elif|endif|define|include|undef|error|emit|expr|sub|endsub|for|pragma)\b)/.test(l));
    assert.deepEqual(bad.map(({ l }) => l.trim()), []);
  });
});
