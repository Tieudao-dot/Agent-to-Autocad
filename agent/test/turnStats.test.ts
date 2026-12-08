/**
 * Việc B of docs/ke-hoach-giam-token-dot-4.md §11: reading the "usage:" / "turn:" lines of a sidecar log back into
 * a table (thinking estimated from the visible part), including logs from before the "turn:" line existed.
 */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { CHARS_PER_TOKEN, parseUsageLog, usageReport, visibleTokens } from '../src/agent/turnStats.js';

const LOG = [
  '2026-12-08T01:00:00.000Z init session=s1 model=claude-opus-5-5 tools=40 skills=[]',
  '2026-12-08T01:00:30.000Z usage: input 6, cache read 24780, cache write 24870, output 3000, tool searches 0',
  '2026-12-08T01:00:30.001Z turn: start new chat, gap -, model claude-opus-5-5 (served claude-opus-5-5), effort high, requests 4 (sdk turns 4), first request: input 3, cache read 0, cache write 24780, written: text 300 chars, tool input 1040 chars, thinking 2 blocks 0 chars',
  '2026-12-08T03:10:00.000Z usage: input 5, cache read 0, cache write 40000, output 900, tool searches 1',
  '2026-12-08T03:10:00.001Z turn: start resume, gap 7770 s, model claude-opus-5-5 (served claude-opus-5-5), effort default, requests 2, first request: input 3, cache read 0, cache write 39000, written: text 150 chars, tool input 0 chars, thinking 0 blocks 0 chars',
  '2026-12-08T03:11:00.000Z usage: input 1, cache read 100, cache write 0, output 50, tool searches 0',
].join('\n');

describe('reading the usage log (việc B)', () => {
  it('pairs each usage line with its turn line; an older line without one still counts', () => {
    const rows = parseUsageLog(LOG);
    assert.equal(rows.length, 3);
    assert.equal(rows[0]!.start, 'new chat');
    assert.equal(rows[0]!.requests, 4);
    assert.equal(rows[0]!.effort, 'high');
    assert.equal(rows[0]!.firstCacheWrite, 24780);
    assert.equal(rows[1]!.start, 'resume');
    assert.equal(rows[1]!.gapS, 7770);
    assert.equal(rows[2]!.start, undefined);
    assert.equal(visibleTokens(rows[0]!), Math.round(300 / CHARS_PER_TOKEN.text + 1040 / CHARS_PER_TOKEN.toolInput));
    assert.equal(visibleTokens(rows[2]!), undefined);
  });

  it('prints thinking ≈ output − visible, the cache read share and what each start read from the cache', () => {
    const rep = usageReport(parseUsageLog(LOG));
    const vis = visibleTokens(parseUsageLog(LOG)[0]!)!;
    assert.match(rep, new RegExp(`\\t3000\\t${vis}\\t${3000 - vis}\\t${Math.round(((3000 - vis) / 3000) * 100)}%`));
    assert.match(rep, /turns 3; output 3950;/);
    assert.match(rep, /resume at .*cache read 0, cache write 39000 ← nothing read from the cache/);
    assert.match(rep, /new chat at .*cache read 0, cache write 24780$/m);
  });
});
