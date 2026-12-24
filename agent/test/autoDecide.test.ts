/** FB-24: "Tự động làm" (docs/spec-tu-dong-lam.md). Off = every question and gate as before. */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { AutoDecide, leavesDrawing } from '../src/agent/autoDecide.js';
import { toSdkUserMessage } from '../src/agent/content.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { AgentSession, type QueryFn } from '../src/agent/session.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';
import { interactionTools } from '../src/tools/interaction.js';

const many = (n: number, from = 1) => Array.from({ length: n }, (_, i) => (i + from).toString(16).toUpperCase());
const text = (context: unknown) => String(toSdkUserMessage(parsePluginMessage({ type: 'user_message', text: 'vẽ tường', context }) as never).message.content);

function setup(on: boolean) {
  const sent: Array<Record<string, any>> = [];
  const auto = new AutoDecide();
  auto.start(on);
  const tools = Object.fromEntries(interactionTools((m) => sent.push(m as never), auto).map((t) => [t.name, t]));
  const call = async (name: string, args: unknown) => ((await tools[name]!.handler(args as never, {} as never)) as { content: Array<{ text: string }> }).content[0]!.text;
  return { sent, auto, call };
}

/** A session whose Claude never answers: gate, noteResult and the Stop hook of a running turn. */
function session(context: unknown) {
  const events: Array<Record<string, any>> = [];
  const never = (() => Object.assign((async function* () { await new Promise(() => {}); })(), { interrupt: async () => {}, close: () => {} })) as unknown as QueryFn;
  const s = new AgentSession({
    emit: (m: unknown) => events.push(m as never), bridge: { call: async (id: string) => ({ id, ok: true, result: {} }), status: () => {} },
    version: 't', workDir: process.env.TMPDIR ?? '/tmp', skillsDir: undefined, log: () => {}, queryFn: never,
  } as never);
  s.sendMessage(parsePluginMessage({ type: 'user_message', text: 'dọn bản vẽ', context }) as never);
  return { s, events };
}

describe('Tự động làm', () => {
  it('the message says it is on, off again, or nothing', () => {
    assert.match(text({ auto_decide: true }), /TỰ ĐỘNG LÀM[\s\S]*do not call ask_user[\s\S]*propose_plan first[\s\S]*project rules > base drawing[\s\S]*record_decision/);
    assert.match(text({ auto_decide: false }), /Tự động làm đã TẮT/);
    for (const c of [{}, { auto_decide: 'x' }]) assert.doesNotMatch(text(c), /Tự động làm|TỰ ĐỘNG LÀM/);
  });

  it('rules: draw by the rule when on, confirm_rule_deviation when off', () => {
    const rules = { name: 'PCCC', text: 'tường = 200 mm', others: 'cửa' };
    assert.match(text({ rules }), /do not draw: call confirm_rule_deviation and end your turn[\s\S]*ask the user about them/);
    const on = text({ rules, auto_decide: true });
    assert.match(on, /draw by the rule and record_decision/);
    assert.doesNotMatch(on, /end your turn|ask the user about them/);
  });

  it('ask_user: popup when off; when on nothing is shown and the answer must be recorded', async () => {
    const q = { questions: [{ question: 'Cửa rộng bao nhiêu?' }] };
    const off = setup(false);
    await off.call('ask_user', q);
    assert.equal(off.sent[0]!.type, 'ask_request');
    const on = setup(true);
    assert.match(await on.call('ask_user', q), /Decide each question yourself/);
    assert.equal(on.sent.length, 0);
    assert.match(on.auto.stopReason() ?? '', /record_decision/);
    assert.equal(on.auto.stopReason(), undefined); // held back once only
    await on.call('record_decision', { problem: 'Chưa có bề rộng cửa', choice: '700', basis: 'assumption' });
    assert.deepEqual({ ...on.sent[0], key: '' }, { type: 'auto_decision', key: '', problem: 'Chưa có bề rộng cửa', choice: '700', basis: 'assumption' });
  });

  it('request_confirmation: card when off, and for print / save also when on', async () => {
    const off = setup(false);
    await off.call('request_confirmation', { text: 'Xóa 57 đối tượng?', handles: many(57) });
    assert.equal(off.sent[0]!.type, 'confirm_request');
    const on = setup(true);
    assert.match(await on.call('request_confirmation', { text: 'Xóa 57 đối tượng?', handles: many(57) }), /do it now/);
    assert.equal(on.sent.length, 0); // the real number is reported by the gate
    await on.call('request_confirmation', { text: 'Xóa layout "A3"?' });
    assert.equal(on.sent[0]!.type, 'auto_decision');
    await on.call('request_confirmation', { text: 'In bản vẽ ra PDF?' });
    assert.equal(on.sent[1]!.type, 'confirm_request');
    for (const t of ['Xuất PDF?', 'Lưu bản vẽ?', 'In ra giấy A3?', 'Save the drawing?', 'Export to DXF?', 'Print layout A3?', 'Ghi ra file mới?', 'Ghi đè nha.dwg?']) assert.equal(leavesDrawing(t), true, t);
    for (const t of ['Xóa 5 chữ in đậm?', 'Xóa layout A3?', 'Sửa lưới trục?']) assert.equal(leavesDrawing(t), false, t);
  });

  it('a print / save confirmation is shown whatever its words or handles', async () => {
    const on = setup(true);
    await on.call('request_confirmation', { text: 'Save the drawing?', handles: many(30) });
    assert.equal(on.sent[0]!.type, 'confirm_request');
    await on.call('request_confirmation', { text: 'Đưa bản này ra ổ D nhé?', tool: 'save_drawing' });
    assert.deepEqual([on.sent[1]!.type, on.sent[1]!.tool], ['confirm_request', 'save_drawing']);
    // the plugin refused the tool: the next confirmation is about it, no matter how it is worded
    on.auto.noteOutput('plot_pdf', false);
    await on.call('request_confirmation', { text: 'Làm bước cuối nhé?', handles: many(3) });
    assert.deepEqual([on.sent[2]!.type, on.sent[2]!.tool], ['confirm_request', undefined]); // shown; only an explicit tool says what the yes allows
    on.auto.noteOutput('plot_pdf', true);
    await on.call('request_confirmation', { text: 'Xóa 3 đường thừa?', handles: many(3) });
    assert.equal(on.sent[3]!.type, 'auto_decision');
    const off = setup(false);
    off.auto.noteOutput('plot_pdf', false);
    await off.call('request_confirmation', { text: 'Xóa 57 đối tượng?' });
    assert.equal('tool' in off.sent[0]!, false);
  });

  it('plans are always shown', async () => {
    const on = setup(true);
    await on.call('propose_plan', { summary: 'Vẽ nhà', steps: ['Tường'] });
    assert.equal(on.sent[0]!.type, 'plan_request');
  });

  it('erasing 50 objects: refused when off, allowed and counted when on', () => {
    const params = { handles: many(50) };
    const off = session({});
    assert.match(off.s.gate('erase_entities', params) ?? '', /Confirmation required/);
    const offAgain = session({ auto_decide: false });
    assert.match(offAgain.s.gate('erase_entities', params) ?? '', /Confirmation required/);
    const on = session({ auto_decide: true });
    assert.equal(on.s.gate('erase_entities', params), undefined);
    on.s.noteResult('erase_entities', params, { ok: false });
    assert.equal(on.events.filter((e) => e.type === 'auto_decision').length, 0); // it failed: nothing to report
    on.s.noteResult('erase_entities', params, { ok: true, result: {} });
    on.s.noteResult('move_entities', { handles: many(3, 200) }, { ok: true, result: {} });
    const d = on.events.filter((e) => e.type === 'auto_decision');
    assert.deepEqual(d.map((e) => [e.key, e.choice]), [['bulk', 'Làm luôn, không hỏi: xóa 50 đối tượng'], ['bulk', 'Làm luôn, không hỏi: xóa 50, sửa 3 đối tượng']]);
    assert.equal(d[1]!.handles.length, 3);
  });

  it('a typed "đồng ý" answers only the question of its own chat, also after another chat ran in between', () => {
    const { s } = session({});
    const send = (text: string, context?: unknown) => s.sendMessage(parsePluginMessage({ type: 'user_message', text, context }) as never);
    const erase = () => s.gate('erase_entities', { handles: many(50) });
    s.switchTo('A');
    send('xóa tường');
    assert.match(erase() ?? '', /Confirmation required/); // chat A asks
    s.switchTo('B');
    send('đồng ý');
    assert.match(erase() ?? '', /Confirmation required/); // not an answer in B
    s.switchTo('A');
    send('đồng ý', { from_tab: 'luồng 2' });
    assert.match(erase() ?? '', /Confirmation required/); // passed on from another chat: not the user's approval
    send('đồng ý');
    assert.equal(erase(), undefined);
  });

  it('the next message without the flag asks again', () => {
    const { s } = session({ auto_decide: true });
    assert.equal(s.gate('erase_entities', { handles: many(50) }), undefined);
    s.sendMessage(parsePluginMessage({ type: 'user_message', text: 'xóa tiếp' }) as never);
    assert.match(s.gate('erase_entities', { handles: many(50) }) ?? '', /Confirmation required/);
  });

  it('small changes and objects drawn in the turn are not reported', () => {
    const { s, events } = session({ auto_decide: true });
    s.noteResult('erase_entities', { handles: many(20) }, { ok: true, result: {} });
    s.noteResult('copy_entities', { handles: ['1'] }, { ok: true, result: { handles: many(40, 500) } });
    s.noteResult('set_entity_props', { handles: many(40, 500) }, { ok: true, result: {} });
    assert.equal(events.filter((e) => e.type === 'auto_decision').length, 0);
  });
});

describe('FB-26: small questions are not asked', () => {
  const q = (question: string, level?: string) => ({ question, ...(level ? { level } : {}) });

  it('the prompt sorts open points into four levels', () => {
    const s10 = SYSTEM_PROMPT.slice(SYSTEM_PROMPT.indexOf('# 10. Ask only when needed'), SYSTEM_PROMPT.indexOf('# Loading more tools'));
    assert.match(s10, /1\. Small[\s\S]*say nothing[\s\S]*2\. Medium[\s\S]*record_decision[\s\S]*Do not ask[\s\S]*3\. Major[\s\S]*ONE call[\s\S]*4\. Critical[\s\S]*always ask/);
    assert.match(s10, /project rules > base drawing standard > the chat and the approved plan > the skill > common practice/);
  });

  it('medium questions are left out and must be recorded; major ones are shown together', async () => {
    const t = setup(false);
    assert.match(await t.call('ask_user', { questions: [q('Cửa WC rộng?', 'medium')] }), /decide each one yourself/);
    assert.equal(t.sent.length, 0);
    assert.match(t.auto.stopReason() ?? '', /1 question/);
    await t.call('record_decision', { problem: 'Cửa WC', choice: '700', basis: 'skill', source: 've-kien-truc' });
    assert.equal(t.sent[0]!.type, 'auto_decision');
    assert.match(await t.call('ask_user', { questions: [q('Nhịp?', 'major'), q('Cao tầng?', 'major'), q('Màu?', 'medium')] }), /1 medium question/);
    assert.deepEqual(t.sent[1]!.questions, [{ question: 'Nhịp?' }, { question: 'Cao tầng?' }]);
  });

  it('a question without a level is always shown', async () => {
    const t = setup(false);
    await t.call('ask_user', { questions: [q('Vẽ ở đâu?')] });
    assert.equal(t.sent[0]!.type, 'ask_request');
  });

  it('"Hỏi kỹ": medium questions are shown, nothing is recorded; "Tự động làm" wins over it', async () => {
    const t = setup(false);
    t.auto.start(false, true);
    await t.call('ask_user', { questions: [q('Cửa WC rộng?', 'medium')] });
    assert.equal(t.sent[0]!.type, 'ask_request');
    assert.match(await t.call('record_decision', { problem: 'a', choice: 'b', basis: 'rule' }), /ask_user instead/);
    assert.equal(t.sent.length, 1);
    t.auto.start(true, true);
    assert.equal(t.auto.careful, false);
    assert.match(text({ ask_level: 'careful' }), /Hỏi kỹ/);
    assert.doesNotMatch(text({ ask_level: 'careful', auto_decide: true }), /Hỏi kỹ/);
    for (const c of [{}, { ask_level: 'x' }]) assert.doesNotMatch(text(c), /Hỏi kỹ/);
  });

  it('erasing 50 objects still needs a confirmation', () => {
    for (const c of [{}, { ask_level: 'careful' }]) assert.match(session(c).s.gate('erase_entities', { handles: many(50) }) ?? '', /Confirmation required/);
  });
});
