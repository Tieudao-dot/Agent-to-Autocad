/**
 * Round 4a of docs/ke-hoach-giam-token-dot-4.md: no SDK side requests (fixed title, no prompt suggestions) and
 * one edit_text call for many texts, counted for the confirmation exactly like the batch it replaces.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import { z } from 'zod';
import { AgentSession } from '../src/agent/session.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { affectedCount, affectedHandles } from '../src/agent/confirmation.js';
import { buildTools } from '../src/tools/index.js';

const session = () =>
  new AgentSession({
    emit: () => {},
    bridge: { call: async (id) => ({ id, ok: true, result: {} }), status: () => {} },
    version: 'test',
    workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-r4-')),
    log: () => {},
    queryFn: (() => ({ [Symbol.asyncIterator]: async function* () {}, interrupt: async () => {}, close: () => {} })) as never,
  });

describe('round 4a: SDK side requests', () => {
  it('T1: the session has a fixed title (no title request per message), named after the drawing', () => {
    const s = session();
    assert.equal(s.buildOptions().title, 'ClaudeCAD');
    s.send('vẽ một đường thẳng', 'du-an.dwg');
    assert.equal(s.buildOptions().title, 'ClaudeCAD · du-an.dwg');
    s.close();
  });

  it('T2: no SDK prompt suggestions; Claude is still told to call suggest_next_steps', () => {
    assert.equal(session().buildOptions().promptSuggestions, false);
    assert.match(SYSTEM_PROMPT, /call suggest_next_steps once/);
  });
});

describe('round 4a: edit_text on many texts (T5)', () => {
  const tools = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
  const t = tools.find((x) => x.name === 'edit_text')!;
  const schema = z.object(t.inputSchema as z.ZodRawShape);
  const hs = Array.from({ length: 180 }, (_, i) => (0x2a0 + i).toString(16).toUpperCase());

  it('takes handles[] with one shared change, or one handle as before', () => {
    assert.equal(schema.safeParse({ handles: hs, height: 350 }).success, true);
    assert.equal(schema.safeParse({ handle: '2A0', text: 'P. NGỦ' }).success, true);
    assert.equal(schema.safeParse({ handles: [], height: 350 }).success, false);
    assert.match(t.description, /ONE call with "handles"/);
  });

  it('counts for the confirmation exactly like the batch of edit_text calls it replaces', () => {
    const batch = { calls: hs.map((h) => ({ tool: 'edit_text', params: { handle: h, height: 350 } })) };
    assert.equal(affectedCount('edit_text', { handles: hs, height: 350 }), affectedCount('batch_execute', batch));
    assert.deepEqual(affectedHandles('edit_text', { handles: hs, height: 350 }), affectedHandles('batch_execute', batch));
    assert.equal(affectedCount('edit_text', { handle: '2A0', text: 'x' }), 1);
  });

  it('is much shorter for Claude to write than the batch', () => {
    const one = JSON.stringify({ handles: hs, height: 350 }).length;
    const batch = JSON.stringify({ calls: hs.map((h) => ({ tool: 'edit_text', params: { handle: h, height: 350 } })) }).length;
    assert.ok(one * 4 < batch, `${one} vs ${batch}`);
  });
});
