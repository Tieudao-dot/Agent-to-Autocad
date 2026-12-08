/**
 * Reads the "usage:" / "turn:" lines of sidecar logs (from ⚙ ▸ Gửi báo cáo lỗi: log/sidecar-*.log) and prints
 * one row per turn: cache read / write, output, the visible part and the thinking estimated from it
 * (docs/ke-hoach-giam-token-dot-4.md §11). Usage: npm run build && npm run read-usage -- <log file or folder>...
 */
import fs from 'node:fs';
import path from 'node:path';
import { parseUsageLog, usageReport } from '../agent/turnStats.js';

const args = process.argv.slice(2);
if (args.length === 0) {
  console.error('npm run read-usage -- <sidecar-*.log | folder> ...');
  process.exit(2);
}
const files: string[] = [];
for (const a of args) {
  if (fs.statSync(a).isDirectory()) {
    for (const f of fs.readdirSync(a).sort()) if (/^sidecar-.*\.log$/.test(f)) files.push(path.join(a, f));
  } else files.push(a);
}
for (const f of files) {
  const rows = parseUsageLog(fs.readFileSync(f, 'utf8'));
  console.log(`## ${path.basename(f)} (${rows.length} turns)`);
  console.log(rows.length ? usageReport(rows) : 'no "usage:" lines');
  console.log('');
}
