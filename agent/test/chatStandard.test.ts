/**
 * Values the user confirmed in the chat win over the skill's tables (set_chat_standard, docs/ke-hoach-tu-kiem.md §11),
 * and a skill that asks for its parameters first is an exception to "skill gives the defaults → just do it".
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { z } from 'zod';
import { summarizeResult } from '../src/agent/content.js';
import { SelfCheckTracker } from '../src/agent/selfCheck.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { buildTools } from '../src/tools/index.js';
import { CHAT_STANDARD_TOOL } from '../src/tools/verify.js';

const here = path.dirname(fileURLToPath(import.meta.url));
const skillsDir = path.resolve(here, '..', '..', '..', 'skills');
const tools = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
const tool = tools.find((t) => t.name === CHAT_STANDARD_TOOL);
const schema = () => z.object(tool!.inputSchema as z.ZodRawShape);

describe('set_chat_standard', () => {
  it('exists, is read-only for the drawing and accepts what the user confirmed', () => {
    assert.ok(tool, 'missing set_chat_standard');
    assert.equal(CHAT_STANDARD_TOOL, 'set_chat_standard');
    assert.equal((tool as { annotations?: { readOnlyHint?: boolean } }).annotations?.readOnlyHint, true);
    const ok = (a: unknown) => assert.equal(schema().safeParse(a).success, true, JSON.stringify(a));
    const bad = (a: unknown) => assert.equal(schema().safeParse(a).success, false, JSON.stringify(a));
    ok({ texts: [{ label: 'Tên phòng', paper_mm: 5 }], dim_text_mm: 3 });
    ok({ layers: [{ name: 'TUONG', color: 1, linetype: 'CONTINUOUS', lineweight: 0.5 }], gap_mm: 5, scale: '1:50' });
    ok({ reset: true });
    bad({ texts: [{ label: 'Tên phòng', paper_mm: -1 }] });
    bad({ texts: [{ paper_mm: 3 }] });
    bad({ layers: [{ name: 'A', color: 300 }] });
  });

  it('the example of each sample skill is a valid call', () => {
    for (const name of ['ve-kien-truc', 've-mep', 've-ha-tang']) {
      const md = fs.readFileSync(path.join(skillsDir, name, 'SKILL.md'), 'utf8');
      const m = md.match(/gọi `set_chat_standard`[^`]*`(\{[^`]+\})`/);
      assert.ok(m, `${name}: no set_chat_standard example`);
      assert.equal(schema().safeParse(JSON.parse(m![1]!)).success, true, `${name}: ${m![1]}`);
    }
  });

  it('is not a change of the drawing for the self-check', () => {
    const t = new SelfCheckTracker();
    t.note(CHAT_STANDARD_TOOL, { texts: [{ label: 'Tên phòng', paper_mm: 5 }] }, { ok: true, result: { saved: 'chữ Tên phòng 5 mm' } });
    assert.equal(t.stopDecision(false).block, false);
  });

  it('shows the saved values in the activity row', () => {
    assert.equal(summarizeResult(CHAT_STANDARD_TOOL, { saved: 'chữ Tên phòng 5 mm; khe hở 5 mm' }).summary, 'chữ Tên phòng 5 mm; khe hở 5 mm');
    assert.equal(summarizeResult(CHAT_STANDARD_TOOL, { saved: '' }).summary, 'dùng lại bảng của skill');
  });
});

describe('system prompt: skills that ask first', () => {
  it('section 10 keeps "just do it" but a skill that asks for parameters must ask', () => {
    const s10 = SYSTEM_PROMPT.slice(SYSTEM_PROMPT.indexOf('# 10. Ask only when needed'), SYSTEM_PROMPT.indexOf('# Snapping'));
    assert.match(s10, /a skill gives the defaults\), just do it/);
    assert.match(s10, /Exception: when a skill says to ask for its parameters before drawing, ask/);
    assert.match(s10, /set_chat_standard/);
  });

  it('the three sample skills ask before the first drawing and point to set_chat_standard', () => {
    for (const name of ['ve-kien-truc', 've-mep', 've-ha-tang']) {
      const md = fs.readFileSync(path.join(skillsDir, name, 'SKILL.md'), 'utf8');
      assert.match(md, /Hỏi thông số trước lần vẽ đầu tiên/, name);
      assert.doesNotMatch(md, /vẫn đọc bảng trong file, nên có thể báo lệch/, `${name}: old workaround text`);
    }
  });
});
