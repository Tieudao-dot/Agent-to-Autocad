/** Tìm theo từ khóa & bộ quy tắc: câu hỏi một lần ngoài đoạn chat (ask), quy tắc trong tin (context.rules). */
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import type { SDKMessage } from '@anthropic-ai/claude-agent-sdk';
import { answerAsk, cleanMeanings, extractJsonArray, type QueryFn } from '../src/agent/ask.js';
import { contextPreamble } from '../src/agent/content.js';
import { parsePluginMessage, type AskMessage, type UserMessage } from '../src/ipc/protocol.js';

function fakeQuery(reply: string, seen?: { prompt?: string; options?: unknown }): QueryFn {
  return ({ prompt, options }) => {
    if (seen) { seen.prompt = prompt; seen.options = options; }
    return (async function* () {
      yield { type: 'result', subtype: 'success', result: reply } as unknown as SDKMessage;
    })();
  };
}

const cfg = (q: QueryFn) => ({ workDir: '.', version: 't', log: () => {}, queryFn: q, model: 'm' });

describe('ask (one-shot, outside the chat)', () => {
  it('parses ask messages and rejects bad ones', () => {
    const m = parsePluginMessage({ type: 'ask', id: 'a1', kind: 'rules', text: '', excerpts: [{ source: 'QCVN06 · Điều 3', text: 'Hành lang ≥ 1,4 m' }, { x: 1 }] }) as AskMessage;
    assert.equal(m.kind, 'rules');
    assert.equal(m.excerpts?.length, 1);
    assert.throws(() => parsePluginMessage({ type: 'ask', id: 'a', kind: 'other', text: '' }));
    assert.throws(() => parsePluginMessage({ type: 'ask', kind: 'meanings', text: 'x' }));
  });

  it('meanings: JSON array, keyword and duplicates removed, no tools, one turn', async () => {
    const seen: { prompt?: string; options?: Record<string, unknown> } = {};
    const r = await answerAsk({ type: 'ask', id: 'q', kind: 'meanings', text: 'lối thoát' },
      cfg(fakeQuery('Đây: ["lối thoát nạn", "Loi thoat", "đường thoát nạn", "đường  thoát nạn", 5]', seen as never)));
    assert.equal(r.ok, true);
    assert.deepEqual(r.items, ['lối thoát nạn', 'đường thoát nạn']);
    assert.deepEqual((seen.options as Record<string, unknown>).tools, []);
    assert.equal((seen.options as Record<string, unknown>).maxTurns, 1);
    assert.equal((seen.options as Record<string, unknown>).persistSession, false);
    assert.match(seen.prompt ?? '', /lối thoát/);
  });

  it('rules: excerpts go in as data, rows come back; bad answers are errors', async () => {
    const seen: { prompt?: string } = {};
    const ok = await answerAsk({ type: 'ask', id: 'r', kind: 'rules', text: '', excerpts: [{ source: 'QCVN06 · Điều 3', text: 'Chiều rộng hành lang không nhỏ hơn 1,4 m.' }] },
      cfg(fakeQuery('[{"object":"hành lang","param":"chiều rộng","op":">=","value":1.4,"unit":"m","kind":"measure"}, 3]', seen)));
    assert.equal(ok.ok, true);
    assert.equal(ok.rules?.length, 1);
    assert.match(seen.prompt ?? '', /\[QCVN06 · Điều 3\]/);
    const bad = await answerAsk({ type: 'ask', id: 'r2', kind: 'rules', text: '', excerpts: [{ source: 's', text: 't' }] }, cfg(fakeQuery('không biết')));
    assert.equal(bad.ok, false);
    const none = await answerAsk({ type: 'ask', id: 'r3', kind: 'rules', text: '' }, cfg(fakeQuery('[]')));
    assert.equal(none.ok, false);
  });

  it('title (FB-25): the first message goes in as data, one short name comes back', async () => {
    const m = parsePluginMessage({ type: 'ask', id: 't', kind: 'title', text: 'vẽ cho tớ lưới trục 5x4' }) as AskMessage;
    const seen: { prompt?: string } = {};
    const r = await answerAsk(m, cfg(fakeQuery('["Lưới  trục 5x4", "thừa"]', seen)));
    assert.deepEqual(r.items, ['Lưới trục 5x4']);
    assert.match(seen.prompt ?? '', /lưới trục 5x4/);
    for (const bad of ['Lưới trục', '[""]', '[3]']) assert.equal((await answerAsk(m, cfg(fakeQuery(bad)))).ok, false, bad);
  });

  it('objects (FB-15): names and counts go in as data, matches come back', async () => {
    const text = JSON.stringify({ objects: [{ object: 'cửa' }], layers: [], blocks: [{ name: 'CUA-01', count: 4 }], pad: 'x'.repeat(2000) });
    const m = parsePluginMessage({ type: 'ask', id: 'o', kind: 'objects', text }) as AskMessage;
    assert.equal(m.text, text);
    const seen: { prompt?: string } = {};
    const r = await answerAsk(m, cfg(fakeQuery('[{"object":"cửa","layers":[],"blocks":["CUA-*"],"shape":""}, "x"]', seen)));
    assert.equal(r.ok, true);
    assert.equal(r.rules?.length, 1);
    assert.match(seen.prompt ?? '', /CUA-01/);
    assert.equal((await answerAsk(m, cfg(fakeQuery('không')))).ok, false);
  });

  it('a failing query becomes an error result, never a throw', async () => {
    const failing: QueryFn = () => (async function* () { throw new Error('offline'); })();
    const r = await answerAsk({ type: 'ask', id: 'x', kind: 'meanings', text: 'pccc' }, cfg(failing));
    assert.equal(r.ok, false);
    assert.match(r.error ?? '', /không kết nối được/);
  });

  it('ask_cancel is parsed and aborts the pending call without an answer', async () => {
    assert.deepEqual(parsePluginMessage({ type: 'ask_cancel', id: 'a1' }), { type: 'ask_cancel', id: 'a1' });
    assert.throws(() => parsePluginMessage({ type: 'ask_cancel' }));
    const ctl = new AbortController();
    let release: () => void = () => {};
    const slow: QueryFn = () => (async function* () {
      await new Promise<void>((r) => { release = r; });
      yield { type: 'result', subtype: 'success', result: '["x"]' } as unknown as SDKMessage;
    })();
    const p = answerAsk({ type: 'ask', id: 'c', kind: 'meanings', text: 'pccc' }, { ...cfg(slow), signal: ctl.signal });
    ctl.abort();
    release();
    const r = await p;
    assert.equal(r.ok, false);
    assert.match(r.error ?? '', /hủy/);
  });

  it('helpers', () => {
    assert.deepEqual(extractJsonArray('```json\n["a"]\n```'), ['a']);
    assert.equal(extractJsonArray('{}'), null);
    assert.deepEqual(cleanMeanings(['PCCC', 'phòng cháy'], 'pccc'), ['phòng cháy']);
  });
});

describe('context.rules', () => {
  it('is parsed, capped and put in the preamble as constraints', () => {
    const m = parsePluginMessage({ type: 'user_message', text: 'vẽ hành lang', context: { rules: { name: 'PCCC dự án A', text: '- hành lang: chiều rộng ≥ 1,4 m', total: 7 } } }) as UserMessage;
    assert.equal(m.context?.rules?.total, 7);
    const pre = contextPreamble(m).join('\n');
    assert.match(pre, /Bộ quy tắc dự án đang bật: "PCCC dự án A"/);
    assert.match(pre, /chiều rộng ≥ 1,4 m/);
    assert.match(pre, /đạt/);
    const none = parsePluginMessage({ type: 'user_message', text: 'x', context: { rules: { name: 'a', text: '  ' } } }) as UserMessage;
    assert.equal(none.context?.rules, undefined);
  });

  it('FB-3: project rules beat the skill; conflicts found by the plugin are passed on', () => {
    const m = parsePluginMessage({
      type: 'user_message', text: 'ghi chú', context: { rules: { name: 'PCCC', text: '- Chữ ghi chú: chiều cao chữ ≥ 3 mm', conflicts: 'Quy tắc "Chữ ghi chú" khác ve-kien-truc: "Ghi chú" 2,5 mm → 3 mm.' } },
    }) as UserMessage;
    const pre = contextPreamble(m).join('\n');
    assert.match(pre, /Priority: these project rules > the base drawing standard > the user's request > the skill/);
    assert.match(pre, /confirm_rule_deviation/);
    assert.match(pre, /Bộ quy tắc khác chuẩn của skill[\s\S]*2,5 mm → 3 mm/);
    const plain = contextPreamble(parsePluginMessage({ type: 'user_message', text: 'x', context: { rules: { name: 'a', text: '- r' } } }) as UserMessage).join('\n');
    assert.doesNotMatch(plain, /khác chuẩn của skill/);
  });

  it('FB-6: base drawing standard, other rules and the choice on the card reach the preamble', () => {
    const pre = (context: Record<string, unknown>) => contextPreamble(parsePluginMessage({ type: 'user_message', text: 'vẽ hành lang rộng 1,2 m', context }) as UserMessage).join('\n');
    const items = ['hành lang · chiều rộng: yêu cầu 1,2 m, quy tắc ≥ 1,4 m'];
    const asked = pre({ deviation: { choice: 'request', items } });
    assert.match(asked, /VẼ THEO YÊU CẦU[\s\S]*do not ask again[\s\S]*yêu cầu 1,2 m, quy tắc ≥ 1,4 m/);
    const rule = pre({ deviation: { choice: 'rule', items } });
    assert.match(rule, /VẼ THEO QUY TẮC/);
    assert.doesNotMatch(rule, /VẼ THEO YÊU CẦU/);
    assert.match(pre({ base_standard: '- layer KT-TUONG: tường' }), /Chuẩn từ bản vẽ gốc[\s\S]*wins over the skill[\s\S]*KT-TUONG/);
    assert.match(pre({ rules: { name: 'a', text: '- r', others: 'vật liệu' } }), /còn có quy tắc về: vật liệu/);
    for (const bad of [{ choice: 'x', items }, { choice: 'rule', items: [] }, { choice: 'rule' }, 'rule']) assert.doesNotMatch(pre({ deviation: bad }), /Người dùng đã chọn/);
    assert.match(SYSTEM_PROMPT, /1\. active project rules[\s\S]*2\. the project's base drawing standard[\s\S]*3\. the user's request[\s\S]*4\. skills/);
  });

  it('FB-15: fixing rule violations: first say how (nothing drawn), then carry out the approved fix', () => {
    const pre = (context: Record<string, unknown>) => contextPreamble(parsePluginMessage({ type: 'user_message', text: 'sửa', context }) as UserMessage).join('\n');
    const items = ['Hành lang chiều rộng ≥ 1400 mm: thông thủy 1200 mm (handle 2A, 2B)'];
    const propose = pre({ rule_fix: { phase: 'propose', items }, plan_first: false });
    assert.match(propose, /do not change the drawing for them yet[\s\S]*propose_plan \(even if plan cards are off\)[\s\S]*handle 2A, 2B/);
    const apply = pre({ rule_fix: { phase: 'apply', items } });
    assert.match(apply, /đã đồng ý cách sửa[\s\S]*rules\.must_fix[\s\S]*handle 2A, 2B/);
    for (const bad of [{ phase: 'x', items }, { phase: 'apply', items: [] }, { phase: 'apply' }, 'apply']) assert.doesNotMatch(pre({ rule_fix: bad }), /vi phạm quy tắc|cách sửa/);
  });
});
