import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';

const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const script = path.join(repo, 'bundle', 'release-channel.mjs');
const BANNER = '**BẢN THỬ** — chưa mở cho mọi máy. Chỉ máy được chủ plugin chọn mới nhận thông báo cập nhật lên bản này.';
const NOTES = 'ClaudeCAD 1.2.3\n\n- SHA-256: ABC\n\n### Điểm mới\n- Một.\n';

function inTemp<T>(body: (dir: string) => T): T {
  const dir = fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-channel-'));
  try {
    return body(dir);
  } finally {
    fs.rmSync(dir, { recursive: true, force: true });
  }
}

const run = (...args: string[]) => {
  const r = spawnSync(process.execPath, [script, ...args], { encoding: 'utf8' });
  return { code: r.status, out: r.stdout };
};

const assets = [{ name: 'ClaudeCAD-1.2.3.zip' }, { name: 'ClaudeCAD-Setup.exe' }, { name: 'latest.json' }, { name: 'install.ps1' }];
const release = (over: Record<string, unknown> = {}) => ({ tag_name: 'v1.2.3', draft: false, prerelease: true, assets, ...over });

/** check-promote the way the workflow calls it: files hold the GitHub API answers (null = no file). */
function check(version: string, rel: unknown, latest: unknown) {
  return inTemp((dir) => {
    const relFile = path.join(dir, 'release.json');
    const latestFile = path.join(dir, 'latest.json');
    if (rel !== null) fs.writeFileSync(relFile, typeof rel === 'string' ? rel : JSON.stringify(rel), 'utf8');
    if (latest !== null) fs.writeFileSync(latestFile, typeof latest === 'string' ? latest : JSON.stringify(latest), 'utf8');
    return run('check-promote', version, relFile, latestFile);
  });
}

describe('release channel: test banner', () => {
  it('goes on top of the description once, and comes off again unchanged', () => {
    inTemp((dir) => {
      const notes = path.join(dir, 'release-notes.md');
      const clean = path.join(dir, 'clean.md');
      fs.writeFileSync(notes, NOTES, 'utf8');
      assert.equal(run('banner', notes).code, 0);
      assert.equal(fs.readFileSync(notes, 'utf8'), `${BANNER}\n\n${NOTES}`);
      assert.equal(run('banner', notes).code, 0);
      assert.equal(fs.readFileSync(notes, 'utf8'), `${BANNER}\n\n${NOTES}`, 'not added twice');
      assert.equal(run('strip-banner', notes, clean).code, 0);
      assert.equal(fs.readFileSync(clean, 'utf8'), NOTES);
    });
  });

  it('strip-banner leaves a description without the banner alone, and handles CRLF', () => {
    inTemp((dir) => {
      const a = path.join(dir, 'a.md');
      const b = path.join(dir, 'b.md');
      fs.writeFileSync(a, NOTES, 'utf8');
      run('strip-banner', a, b);
      assert.equal(fs.readFileSync(b, 'utf8'), NOTES);
      fs.writeFileSync(a, `${BANNER}\r\n\r\nClaudeCAD 1.2.3\r\n`, 'utf8');
      run('strip-banner', a, b);
      assert.equal(fs.readFileSync(b, 'utf8'), 'ClaudeCAD 1.2.3\n');
    });
  });
});

describe('release channel: opening a test release to everyone', () => {
  it('accepts a pre-release newer than the latest release', () => {
    const r = check('1.2.3', release(), { tag_name: 'v1.2.2' });
    assert.equal(r.code, 0);
    assert.match(r.out, /OK: release v1\.2\.3 can be opened/);
  });

  it('compares versions as numbers: 0.9.10 is newer than 0.9.9', () => {
    assert.equal(check('0.9.10', release({ tag_name: 'v0.9.10' }), { tag_name: 'v0.9.9' }).code, 0);
    assert.equal(check('0.9.9', release({ tag_name: 'v0.9.9' }), { tag_name: 'v0.9.10' }).code, 1);
  });

  it('accepts the very first release (no latest yet)', () => {
    assert.equal(check('1.2.3', release(), null).code, 0);
  });

  it('says so when the release is already open, without failing', () => {
    const r = check('1.2.3', release({ prerelease: false }), { tag_name: 'v1.2.3' });
    assert.equal(r.code, 0);
    assert.match(r.out, /ALREADY/);
  });

  it('refuses a test release older than or equal to the latest release', () => {
    const r = check('1.2.3', release(), { tag_name: 'v1.2.4' });
    assert.equal(r.code, 1);
    assert.match(r.out, /REFUSED: 1\.2\.3 is not newer than the latest release 1\.2\.4/);
    assert.equal(check('1.2.3', release(), { tag_name: 'v1.2.3' }).code, 1);
  });

  it('refuses an old full release that is not the latest one', () => {
    assert.equal(check('1.2.3', release({ prerelease: false }), { tag_name: 'v1.2.4' }).code, 1);
  });

  it('refuses a missing release, another tag, a draft, a bad version, and an API error answer', () => {
    assert.equal(check('1.2.3', null, { tag_name: 'v1.2.2' }).code, 1);
    assert.equal(check('1.2.3', release({ tag_name: 'v1.2.4' }), { tag_name: 'v1.2.2' }).code, 1);
    assert.equal(check('1.2.3', release({ draft: true }), { tag_name: 'v1.2.2' }).code, 1);
    assert.equal(check('v1.2.3', release(), { tag_name: 'v1.2.2' }).code, 1);
    assert.equal(check('1.2', release({ tag_name: 'v1.2' }), { tag_name: 'v1.1.0' }).code, 1);
    assert.equal(check('1.2.3', '{"message":"Not Found","status":"404"}', { tag_name: 'v1.2.2' }).code, 1);
    assert.equal(check('1.2.3', 'not json', { tag_name: 'v1.2.2' }).code, 1);
  });

  it('refuses a release without the installer or the update manifest', () => {
    const r = check('1.2.3', release({ assets: [{ name: 'ClaudeCAD-1.2.3.zip' }, { name: 'latest.json' }] }), { tag_name: 'v1.2.2' });
    assert.equal(r.code, 1);
    assert.match(r.out, /has no ClaudeCAD-Setup\.exe/);
    assert.equal(check('1.2.3', release({ assets: [{ name: 'ClaudeCAD-Setup.exe' }] }), { tag_name: 'v1.2.2' }).code, 1);
  });

  it('prints the usage and exits 2 without a known command', () => {
    assert.equal(run().code, 2);
    assert.equal(run('check-promote', '1.2.3').code, 2);
  });
});

/** publish-mode the way the workflow calls it: exit code and output of `gh release view`. */
function mode(ref: string, exit: number, output: string | null, manual = false) {
  return inTemp((dir) => {
    const file = path.join(dir, 'release-view.txt');
    if (output !== null) fs.writeFileSync(file, output, 'utf8');
    const r = run('publish-mode', ref, String(manual), String(exit), file);
    return { code: r.code, out: r.out.trim().split(/\r?\n/) };
  });
}

describe('release channel: what a run may publish', () => {
  const MAIN = 'refs/heads/main';
  const TAG = 'refs/tags/v1.2.3';
  const NOTHING = ['new=false', 'official=false'];

  it('a tag whose version already has a release publishes nothing (a release made by hand pushes its tag)', () => {
    assert.deepEqual(mode(TAG, 0, 'title: ClaudeCAD v1.2.3 (bản thử)\nprerelease: true'), { code: 0, out: NOTHING });
    assert.deepEqual(mode(TAG, 0, 'title: ClaudeCAD v1.2.3'), { code: 0, out: NOTHING });
  });

  it('main with an already released version publishes nothing', () => {
    assert.deepEqual(mode(MAIN, 0, 'title: ClaudeCAD v1.2.3'), { code: 0, out: NOTHING });
  });

  it('a manual "release" of a version that already has a release is refused, from any ref', () => {
    for (const ref of [MAIN, TAG, 'refs/heads/claude/release'])
      assert.deepEqual(mode(ref, 0, 'title: ClaudeCAD v1.2.3 (bản thử)', true), { code: 1, out: NOTHING }, ref);
  });

  it('an unused version: test release from main, release for everyone from a tag or a manual "release"', () => {
    assert.deepEqual(mode(MAIN, 1, 'release not found\n'), { code: 0, out: ['new=true', 'official=false'] });
    assert.deepEqual(mode(TAG, 1, 'release not found\n'), { code: 0, out: ['new=false', 'official=true'] });
    for (const ref of [MAIN, 'refs/heads/claude/release'])
      assert.deepEqual(mode(ref, 1, 'release not found\n', true), { code: 0, out: ['new=false', 'official=true'] }, ref);
  });

  it('no clear answer from GitHub: refused, nothing published', () => {
    for (const manual of [false, true])
      for (const ref of [MAIN, TAG])
        for (const output of ['HTTP 503: Service Unavailable', 'error connecting to api.github.com', '', null])
          assert.deepEqual(mode(ref, 1, output, manual), { code: 1, out: NOTHING }, `${ref} ${manual}: ${output}`);
  });

  it('any other ref publishes nothing', () => {
    for (const ref of ['refs/heads/claude/release', 'refs/pull/9/merge', 'refs/heads/v1.2.3', 'refs/tags/trial-1.2.3'])
      assert.deepEqual(mode(ref, 1, 'release not found'), { code: 0, out: NOTHING }, ref);
  });
});

describe('release channel: the workflow', () => {
  // a Windows checkout has CRLF line ends
  const yml = fs.readFileSync(path.join(repo, '.github', 'workflows', 'build.yml'), 'utf8').replace(/\r\n/g, '\n');

  it('publishes a new version on main as a pre-release that is not the latest release', () => {
    assert.match(yml, /prerelease: \$\{\{ steps\.rel\.outputs\.new == 'true' \}\}/);
    assert.match(yml, /make_latest: \$\{\{ steps\.rel\.outputs\.new == 'true' && 'false' \|\| 'true' \}\}/);
    assert.match(yml, /release-channel\.mjs banner release-notes\.md/);
  });

  it('publishes only through the "not published yet" check, whatever started the run', () => {
    const step = (name: string) => {
      const at = yml.indexOf(`- name: ${name}`);
      assert.ok(at > 0, `step "${name}"`);
      const next = yml.indexOf('\n      - name:', at + 1);
      return yml.slice(at, next > 0 ? next : undefined);
    };
    const check = step('Version not published yet?');
    assert.ok(
      check.includes("if: inputs.release || (github.event_name == 'push' && (github.ref == 'refs/heads/main' || startsWith(github.ref, 'refs/tags/v')))"),
    );
    assert.match(check, /release-channel\.mjs publish-mode/);
    for (const name of ['Activation service configured?', 'Release (a tag without a release'])
      assert.match(step(name), /\n +if: steps\.rel\.outputs\.official == 'true' \|\| steps\.rel\.outputs\.new == 'true'\n/, name);
    assert.equal(yml.split('softprops/action-gh-release').length - 1, 1, 'one publishing step');
  });

  it('has a promote run that checks before it changes the release, and does not build', () => {
    assert.match(yml, /promote:\s*\n\s+description:/);
    const job = yml.slice(yml.indexOf('\n  promote:'));
    assert.ok(job.indexOf('check-promote') > 0 && job.indexOf('check-promote') < job.indexOf('-X PATCH'), 'check comes before the change');
    assert.doesNotMatch(job, /dotnet build|make-bundle/);
    assert.match(yml, /windows:\s*\n\s+if: \$\{\{ !inputs\.promote \}\}/);
  });
});
