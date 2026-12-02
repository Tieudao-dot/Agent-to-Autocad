// The test channel of ClaudeCAD releases (docs/ke-hoach-kenh-thu.md).
//
// A new version merged to main is published as a GitHub pre-release: "releases/latest" (what every installed
// plugin reads) keeps pointing at the previous release, so only the machines the owner chooses in the device
// sheet are told about it. After testing, the "promote" run of the workflow opens that same release to everyone.
//
//   node bundle/release-channel.mjs banner <release-notes file>
//       puts the test banner on top of the description of a pre-release
//   node bundle/release-channel.mjs strip-banner <in file> <out file>
//       the description without the banner (for the promoted release)
//   node bundle/release-channel.mjs check-promote <version> <release.json> <latest.json>
//       exit 0 when release v<version> may be opened to everyone, else exit 1 with the reason.
//       release.json / latest.json: GitHub API answers for releases/tags/v<version> and releases/latest
//       (a missing or unreadable file counts as "no such release").
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

export const BANNER =
  '**BẢN THỬ** — chưa mở cho mọi máy. Chỉ máy được chủ plugin chọn mới nhận thông báo cập nhật lên bản này.';

const VERSION = /^\d{1,4}\.\d{1,4}\.\d{1,4}$/;
const REQUIRED_ASSETS = ['ClaudeCAD-Setup.exe', 'latest.json'];

/** -1 / 0 / 1 for two X.Y.Z versions, compared number by number (0.9.10 > 0.9.9). */
export function compareVersions(a, b) {
  const x = String(a).split('.').map(Number);
  const y = String(b).split('.').map(Number);
  for (let i = 0; i < 3; i++) {
    const d = (x[i] || 0) - (y[i] || 0);
    if (d) return d < 0 ? -1 : 1;
  }
  return 0;
}

export function addBanner(body) {
  const text = String(body ?? '').replace(/^﻿/, '');
  return hasBanner(text) ? text : `${BANNER}\n\n${text}`;
}

export function hasBanner(body) {
  return String(body ?? '').replace(/^﻿/, '').split(/\r?\n/)[0].trim() === BANNER;
}

/** The description without the test banner (and the blank lines right under it); unchanged when there is none. */
export function stripBanner(body) {
  const text = String(body ?? '').replace(/^﻿/, '');
  if (!hasBanner(text)) return text;
  const lines = text.split(/\r?\n/).slice(1);
  while (lines.length && lines[0].trim() === '') lines.shift();
  return lines.join('\n');
}

/**
 * May release v<version> be opened to everyone?
 * release: the GitHub release of that tag (or null), latest: the current "latest" release (or null).
 * { ok, reason, already }: already = it is the latest release and not a pre-release, nothing to do.
 */
export function checkPromote(version, release, latest) {
  if (!VERSION.test(String(version ?? ''))) return { ok: false, reason: `"${version}" is not a version like 0.9.13` };
  const tag = `v${version}`;
  if (!release || release.tag_name !== tag) return { ok: false, reason: `there is no release ${tag}` };
  if (release.draft) return { ok: false, reason: `release ${tag} is a draft` };
  const names = (release.assets || []).map((a) => a && a.name);
  const missing = REQUIRED_ASSETS.filter((n) => !names.includes(n));
  if (missing.length) return { ok: false, reason: `release ${tag} has no ${missing.join(', ')}` };

  const latestTag = latest && typeof latest.tag_name === 'string' ? latest.tag_name : '';
  const latestVersion = latestTag.replace(/^v/, '');
  if (!release.prerelease) {
    if (latestTag === tag) return { ok: true, already: true, reason: `release ${tag} is already open to everyone` };
    return { ok: false, reason: `release ${tag} is not a test release and not the latest one (latest: ${latestTag || 'none'})` };
  }
  if (VERSION.test(latestVersion) && compareVersions(version, latestVersion) <= 0)
    return { ok: false, reason: `${version} is not newer than the latest release ${latestVersion}: an older test release is never opened` };
  return { ok: true, already: false, reason: `release ${tag} can be opened to everyone (latest now: ${latestTag || 'none'})` };
}

function readJson(file) {
  try {
    const value = JSON.parse(fs.readFileSync(file, 'utf8').replace(/^﻿/, ''));
    return value && typeof value === 'object' && typeof value.tag_name === 'string' ? value : null;
  } catch {
    return null;
  }
}

function main(argv) {
  const [command, a, b, c] = argv;
  if (command === 'banner' && a) {
    fs.writeFileSync(a, addBanner(fs.readFileSync(a, 'utf8')), 'utf8');
    console.log('release channel: test banner added');
    return 0;
  }
  if (command === 'strip-banner' && a && b) {
    fs.writeFileSync(b, stripBanner(fs.readFileSync(a, 'utf8')), 'utf8');
    console.log('release channel: description without the test banner written');
    return 0;
  }
  if (command === 'check-promote' && a && b && c) {
    const result = checkPromote(a, readJson(b), readJson(c));
    console.log(`release channel: ${result.ok ? (result.already ? 'ALREADY' : 'OK') : 'REFUSED'}: ${result.reason}`);
    return result.ok ? 0 : 1;
  }
  console.log('release channel: usage: banner <file> | strip-banner <in> <out> | check-promote <version> <release.json> <latest.json>');
  return 2;
}

if (process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url)) process.exit(main(process.argv.slice(2)));
