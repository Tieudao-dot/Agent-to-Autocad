/** FB-10: ask_user, questions shown in a popup (docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 20). */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { z } from 'zod';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { ALWAYS_LOADED } from '../src/tools/core.js';
import { interactionTools, LOCAL_TOOL_NAMES } from '../src/tools/interaction.js';

describe('ask_user', () => {
  const sent: Array<Record<string, unknown>> = [];
  const t = interactionTools((m) => sent.push(m as never)).find((x) => x.name === 'ask_user')!;

  it('is always loaded and answered by the sidecar', () => {
    assert.ok(t);
    assert.ok(ALWAYS_LOADED.has('ask_user'));
    assert.ok(LOCAL_TOOL_NAMES.includes('ask_user'));
  });

  it('sends the questions and tells Claude to end the turn', async () => {
    const questions = [{ question: 'Hành lang rộng bao nhiêu?', why: 'chưa có số', options: [{ label: '1,4 m' }, { label: '1,8 m' }] }];
    const r = (await t.handler({ questions } as never, {} as never)) as { content: Array<{ text: string }> };
    assert.equal(sent.length, 1);
    assert.equal(sent[0]!.type, 'ask_request');
    assert.deepEqual(sent[0]!.questions, questions);
    assert.match(r.content[0]!.text, /End your turn/);
  });

  it('passes the explanation for the upper part of the popup, only when there is one', async () => {
    sent.length = 0;
    const questions = [{ question: 'Theo điều nào?' }];
    await t.handler({ questions, context: ' | a | b | ' } as never, {} as never);
    await t.handler({ questions, context: '  ' } as never, {} as never);
    assert.equal(sent[0]!.context, '| a | b |');
    assert.equal('context' in sent[1]!, false);
  });

  it('limits questions and options', () => {
    const s = z.object(t.inputSchema as z.ZodRawShape);
    const q = (n: number) => ({ question: 'a', options: Array.from({ length: n }, (_, i) => ({ label: `${i}` })) });
    assert.equal(s.safeParse({ questions: [q(4)] }).success, true);
    assert.equal(s.safeParse({ questions: [q(5)] }).success, false);
    assert.equal(s.safeParse({ questions: [] }).success, false);
    assert.equal(s.safeParse({ questions: Array.from({ length: 9 }, () => q(2)) }).success, false);
  });

  it('the prompt sends questions there, not into the reply text', () => assert.match(SYSTEM_PROMPT, /ask one short question with ask_user/));
});
