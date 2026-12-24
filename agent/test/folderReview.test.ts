/** FB-8: a folder review goes through every file (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 18). */
import assert from 'node:assert/strict';
import * as fs from 'node:fs';
import * as os from 'node:os';
import * as path from 'node:path';
import { describe, it } from 'node:test';
import { asksForReview, FolderReviewTracker, MAX_REVIEW_NAGS, REVIEW_TOOL } from '../src/agent/folderReview.js';
import { AgentSession } from '../src/agent/session.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';

const step = (state: string, remaining = 0) => ({ ok: true, result: { state, progress: { remaining } } });

describe('folder review: which messages ask for it', () => {
  for (const t of [
    'Rà soát tài liệu dự án giúp tớ',
    'rà soát các file trong folder rồi báo cáo',
    'check lại các file tài liệu để list ra các quy tắc cần lưu ý',
    'Đọc hết tài liệu trong thư mục',
    'kiểm tra toàn bộ hồ sơ xem thiếu gì',
    'Liệt kê các quy tắc cần lưu ý trong tài liệu dự án',
    'đọc tất cả các file, kể cả QCVN06.docx',
    'đọc thư mục dự án',
  ]) it(`yes: ${t}`, () => assert.equal(asksForReview(t), true));
  for (const t of [
    'vẽ hành lang rộng 1,4 m',
    'chiều rộng cửa thoát nạn là bao nhiêu',
    'trong thư mục có những file gì',
    'đọc file QCVN06.docx',
    'kiểm tra bản vẽ',
    'rà soát bản vẽ đang mở',
    'vẽ theo quy tắc',
  ]) it(`no: ${t}`, () => assert.equal(asksForReview(t), false));
});

describe('folder review: the turn does not end before the list does', () => {
  it('asked but not run, then half way, then done', () => {
    const t = new FolderReviewTracker();
    t.start('rà soát tài liệu', true);
    const d = t.stopDecision(false);
    assert.equal(d.block, true);
    assert.match((d as { reason: string }).reason, /has not run/);
    t.note('folder_read', { ok: true, result: {} }); // files picked by Claude do not count
    assert.equal(t.stopDecision(false).block, true);
    t.note(REVIEW_TOOL, step('more', 7));
    const m = t.stopDecision(false);
    assert.match((m as { reason: string }).reason, /7 file/);
    t.note(REVIEW_TOOL, step('done'));
    assert.deepEqual(t.stopDecision(false), { block: false });
    assert.equal(t.needsReport, false);
  });

  it('a review Claude began by itself is finished too', () => {
    const t = new FolderReviewTracker();
    t.start('dầm D1 dùng thép gì', true);
    assert.equal(t.stopDecision(false).block, false);
    t.note(REVIEW_TOOL, step('more', 2));
    assert.equal(t.stopDecision(false).block, true);
  });

  it('gives up after some blocks without progress and asks for the report', () => {
    const t = new FolderReviewTracker();
    t.start('rà soát tài liệu', true);
    for (let i = 0; i < MAX_REVIEW_NAGS; i++) assert.equal(t.stopDecision(false).block, true);
    assert.equal(t.stopDecision(false).block, false);
    assert.equal(t.needsReport, true);
  });

  it('never holds a stopped turn, a chat without folder, a failing tool', () => {
    const t = new FolderReviewTracker();
    t.start('rà soát tài liệu', true);
    assert.equal(t.stopDecision(true).block, false);
    t.note(REVIEW_TOOL, { ok: false });
    assert.equal(t.stopDecision(false).block, false);
    t.start('rà soát tài liệu', false);
    assert.equal(t.stopDecision(false).block, false);
  });

  it('"đọc tiếp" goes on only after a paused review of the same chat', () => {
    const t = new FolderReviewTracker();
    t.start('đọc tiếp', true);
    assert.equal(t.required, false);
    t.start('rà soát tài liệu', true);
    t.note(REVIEW_TOOL, step('paused', 5));
    assert.equal(t.stopDecision(false).block, false);
    t.start('đọc tiếp đi', true);
    assert.equal(t.required, true);
    t.forget();
    t.start('đọc tiếp đi', true);
    assert.equal(t.required, false);
  });

  it('the prompt no longer lets Claude pick files in a review', () => {
    assert.doesNotMatch(SYSTEM_PROMPT, /List first, read only what the request needs/);
    assert.match(SYSTEM_PROMPT, /folder_review repeatedly/);
  });
});

describe('folder review: the Stop hook of the session', () => {
  it('holds the turn back, then lets the plugin report what was not read', async () => {
    const calls: Array<[string, Record<string, unknown>]> = [];
    const queryFn = (() => Object.assign((async function* () { await new Promise(() => {}); })(), { interrupt: async () => {}, close: () => {} })) as never;
    const s = new AgentSession({
      emit: () => {},
      bridge: { call: async (tool, params) => { calls.push([tool, params]); return { id: 'x', ok: true, result: {} }; }, status: () => {} },
      version: 'test', workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-review-')), log: () => {}, queryFn,
    });
    s.sendMessage({ type: 'user_message', text: 'rà soát tài liệu dự án', folder: { name: 'DuAn' } } as never);
    const hook = s.buildOptions().hooks!.Stop![0]!.hooks[0]!;
    const stop = () => hook({ hook_event_name: 'Stop' } as never, undefined, { signal: new AbortController().signal }) as Promise<{ decision?: string }>;
    for (let i = 0; i < MAX_REVIEW_NAGS; i++) assert.equal((await stop()).decision, 'block');
    assert.equal(calls.length, 0);
    assert.deepEqual(await stop(), {});
    assert.deepEqual(calls, [[REVIEW_TOOL, { report: true }]]);
    s.noteResult(REVIEW_TOOL, {}, step('done'));
    assert.deepEqual(await stop(), {});
    assert.equal(calls.length, 1);
  });
});
