/**
 * "Nén ngay" (docs/ke-hoach-giam-token-dot-4.md §8): the palette asks to compact a long conversation. The sidecar
 * sends the SDK's /compact as a hidden message, never streams its summary as an answer, and reports the sizes.
 * turn_end carries the real conversation size (last request), not the sum of the turn's requests.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import type { SDKMessage, SDKUserMessage } from '@anthropic-ai/claude-agent-sdk';
import { AgentSession, COMPACT_INSTRUCTIONS, type QueryFn } from '../src/agent/session.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';
import type { SidecarToPlugin } from '../src/ipc/protocol.js';

type Push = (m: SDKMessage) => void;

/** A fake SDK query: the script sees every user message the session pushes. */
function fakeQuery(onUser: (m: SDKUserMessage, push: Push) => void): QueryFn {
  return ((params: { prompt: AsyncIterable<SDKUserMessage> }) => {
    const queue: SDKMessage[] = [];
    let wake: (() => void) | undefined;
    const push: Push = (m) => {
      queue.push(m);
      wake?.();
    };
    void (async () => {
      for await (const m of params.prompt) onUser(m, push);
    })();
    const gen = (async function* () {
      while (true) {
        if (queue.length) {
          yield queue.shift()!;
          continue;
        }
        await new Promise<void>((r) => (wake = r));
        wake = undefined;
      }
    })();
    return Object.assign(gen, { interrupt: async () => {}, close: () => {}, setModel: async () => {}, applyFlagSettings: async () => {} });
  }) as unknown as QueryFn;
}

const init = { type: 'system', subtype: 'init', session_id: 's1', model: 'claude-opus-5-5', apiKeySource: 'oauth', tools: [], skills: [] } as unknown as SDKMessage;
const assistant = (input: number, cacheRead: number, output: number) =>
  ({ type: 'assistant', parent_tool_use_id: null, session_id: 's1', message: { content: [{ type: 'text', text: 'ok' }], usage: { input_tokens: input, cache_read_input_tokens: cacheRead, cache_creation_input_tokens: 0, output_tokens: output } } }) as unknown as SDKMessage;
const result = (extra: Record<string, unknown> = {}) => ({ type: 'result', subtype: 'success', is_error: false, session_id: 's1', usage: { input_tokens: 1, cache_read_input_tokens: 900000, output_tokens: 10 }, ...extra }) as unknown as SDKMessage;
const tick = (ms = 30) => new Promise((r) => setTimeout(r, ms));

function makeSession(onUser: (m: SDKUserMessage, push: Push) => void) {
  const events: SidecarToPlugin[] = [];
  const s = new AgentSession({
    emit: (m) => events.push(m),
    bridge: { call: async (id) => ({ id, ok: true, result: {} }), status: () => {} },
    version: 'test',
    workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-compact-')),
    log: () => {},
    queryFn: fakeQuery(onUser),
  });
  return { s, events };
}

const text = (m: SDKUserMessage) => (typeof m.message.content === 'string' ? m.message.content : JSON.stringify(m.message.content));

describe('compacting a long conversation ("Nén ngay")', () => {
  it('turn_end carries the size of the conversation (the last request), not the sum of the turn', async () => {
    const { s, events } = makeSession((_m, push) => {
      push(init);
      push(assistant(5, 400000, 100)); // first request of the turn
      push(assistant(5, 650000, 200)); // last request: the conversation is now ~650k
      push(result());
    });
    s.send('vẽ thêm', 'a.dwg');
    await tick();
    const end = events.find((e) => e.type === 'turn_end') as { context_tokens?: number; usage?: { input_tokens: number } };
    assert.equal(end.context_tokens, 650205);
    assert.ok(end.usage!.input_tokens > 0);
  });

  it('sends /compact as a hidden message, keeps its summary out of the chat and reports the sizes', async () => {
    const seen: string[] = [];
    const { s, events } = makeSession((m, push) => {
      seen.push(text(m));
      push(init);
      if (text(m).startsWith('/compact')) {
        // the summary request streams too: it must not become Claude's answer
        push({ type: 'stream_event', parent_tool_use_id: null, session_id: 's1', uuid: 'u', event: { type: 'content_block_delta', index: 0, delta: { type: 'text_delta', text: 'TÓM TẮT' } } } as unknown as SDKMessage);
        push({ type: 'system', subtype: 'compact_boundary', session_id: 's1', compact_metadata: { trigger: 'manual', pre_tokens: 650000, post_tokens: 4200 } } as unknown as SDKMessage);
        push(result());
      } else {
        push(assistant(5, 650000, 200));
        push(result());
      }
    });
    s.send('vẽ thêm', 'a.dwg');
    await tick();
    s.compact();
    await tick();
    assert.equal(seen.length, 2);
    assert.equal(seen[1], `/compact ${COMPACT_INSTRUCTIONS}`);
    assert.ok(!events.some((e) => e.type === 'agent_text' && JSON.stringify(e).includes('TÓM TẮT')), 'summary streamed as an answer');
    assert.equal(events.filter((e) => e.type === 'turn_end').length, 1, 'the compaction is not a turn');
    assert.deepEqual(events.find((e) => e.type === 'compact_end'), { type: 'compact_end', ok: true, pre_tokens: 650000, post_tokens: 4200 });
  });

  it('refuses while a turn runs or when there is nothing to compact, and reports a failed compaction', async () => {
    const empty = makeSession(() => {});
    empty.s.compact();
    assert.deepEqual(empty.events.at(-1), { type: 'compact_end', ok: false, error: 'Chưa có hội thoại để nén.' });

    let release: () => void = () => {};
    const { s, events } = makeSession((m, push) => {
      push(init);
      if (text(m).startsWith('/compact')) push(result({ subtype: 'error_during_execution', is_error: true }));
      else release = () => push(result());
    });
    s.send('vẽ thêm', 'a.dwg');
    await tick();
    s.compact(); // the turn is still running
    assert.equal((events.at(-1) as { type: string; ok?: boolean }).ok, false);
    release();
    await tick();
    s.compact();
    await tick();
    const end = events.filter((e) => e.type === 'compact_end').at(-1) as { ok: boolean; error?: string };
    assert.equal(end.ok, false);
    assert.match(end.error!, /lịch sử giữ nguyên/);
  });

  it('the plugin message "compact" is part of the protocol', () => {
    assert.deepEqual(parsePluginMessage({ type: 'compact' }), { type: 'compact' });
  });
});
