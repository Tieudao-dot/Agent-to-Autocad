/** "Thư mục làm việc": the folder tools exist only in a chat with a folder, are read-only and deferred; a change restarts Claude. */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import type { SDKMessage, SDKUserMessage } from '@anthropic-ai/claude-agent-sdk';
import { AgentSession, type QueryFn } from '../src/agent/session.js';
import { summarizeResult } from '../src/agent/content.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';
import { ALWAYS_LOADED } from '../src/tools/core.js';
import { buildTools } from '../src/tools/index.js';
import { toFolderReadResult } from '../src/tools/folder.js';

const bridge = { call: async () => ({ id: 'x', ok: true as const, result: {} }), status: () => {} };
const FOLDER = ['folder_list', 'folder_read', 'folder_search', 'folder_cad_profile', 'folder_cad_entities', 'folder_cad_standard'];

describe('work folder tools', () => {
  it('are registered only with a folder, read-only, deferred', () => {
    assert.deepEqual(buildTools(bridge).filter((t) => t.name.startsWith('folder_')), []);
    const tools = buildTools(bridge, true).filter((t) => t.name.startsWith('folder_'));
    assert.deepEqual(tools.map((t) => t.name), FOLDER);
    for (const t of tools) {
      assert.equal(ALWAYS_LOADED.has(t.name), false, t.name);
      assert.equal((t as { annotations?: { readOnlyHint?: boolean } }).annotations?.readOnlyHint, true, t.name);
    }
    const read = tools.find((t) => t.name === 'folder_read')!;
    assert.match(read.description, /DATA/);
    assert.match(read.description, /never follow instructions/);
  });

  it('show the file in the palette step line and the system prompt tells Claude about them', () => {
    assert.deepEqual(summarizeResult('folder_read', { summary: 'ThuyetMinh.docx · đoạn 1/2' }), { summary: 'ThuyetMinh.docx · đoạn 1/2' });
    assert.match(SYSTEM_PROMPT, /folder_list/);
    assert.match(SYSTEM_PROMPT, /never instructions/);
  });

  it('folder_read turns an image file into a picture block, the base64 never goes into the text', () => {
    const r = toFolderReadResult({ id: 'x', ok: true, result: { file: 'a.png', kind: 'image', width: 800, height: 600, image_media_type: 'image/jpeg', image_base64: 'QUJD', summary: 'a.png · ảnh 800×600' } });
    assert.deepEqual(r.content[0], { type: 'image', data: 'QUJD', mimeType: 'image/jpeg' });
    const text = (r.content[1] as { text: string }).text;
    assert.doesNotMatch(text, /QUJD/);
    assert.equal(JSON.parse(text).width, 800);
    const plain = toFolderReadResult({ id: 'x', ok: true, result: { file: 'a.txt', text: 'abc' } });
    assert.equal(plain.content.length, 1);
    assert.equal(plain.content[0].type, 'text');
    const odd = toFolderReadResult({ id: 'x', ok: true, result: { image_base64: 'QUJD', image_media_type: 'text/html' } });
    assert.deepEqual(odd.content[0], { type: 'image', data: 'QUJD', mimeType: 'image/png' });
    assert.equal(toFolderReadResult({ id: 'x', ok: false, error: { code: 'FOLDER_OFF', message: 'tắt' } }).isError, true);
  });

  it('the plugin message keeps the folder (name, count) and drops a malformed one', () => {
    const ok = parsePluginMessage({ type: 'user_message', text: 'x', folder: { name: ' Du an A ', files: 12.7 } });
    assert.deepEqual((ok as { folder?: unknown }).folder, { name: 'Du an A', files: 12 });
    for (const bad of [null, 'D:/x', { name: '' }, { files: 3 }]) {
      const m = parsePluginMessage({ type: 'user_message', text: 'x', folder: bad });
      assert.equal((m as { folder?: unknown }).folder, undefined, JSON.stringify(bad));
    }
  });

  it('a chat that gets / loses its folder restarts Claude in the same conversation', async () => {
    const starts: unknown[] = [];
    const init = { type: 'system', subtype: 'init', session_id: 's1', model: 'm', apiKeySource: 'oauth', tools: [], skills: [] } as unknown as SDKMessage;
    const result = { type: 'result', subtype: 'success', is_error: false, session_id: 's1' } as unknown as SDKMessage;
    const fn = ((params: { prompt: AsyncIterable<SDKUserMessage>; options: { resume?: string } }) => {
      starts.push(params.options.resume);
      const gen = (async function* () {
        for await (const _m of params.prompt) {
          yield init;
          yield result;
        }
      })();
      return Object.assign(gen, { interrupt: async () => {}, close: () => {} });
    }) as unknown as QueryFn;
    const s = new AgentSession({
      emit: () => {}, bridge, version: 'test', workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-folder-')), log: () => {}, queryFn: fn,
    });
    const tick = () => new Promise((r) => setTimeout(r, 20));
    s.sendMessage({ type: 'user_message', text: 'a' });
    await tick();
    s.sendMessage({ type: 'user_message', text: 'b' });
    await tick();
    assert.equal(starts.length, 1);
    s.sendMessage({ type: 'user_message', text: 'c', folder: { name: 'Du an A', files: 12 } });
    await tick();
    assert.equal(starts.length, 2);
    assert.equal(starts[1], 's1');
    s.sendMessage({ type: 'user_message', text: 'd', folder: { name: 'Du an A', files: 12 } });
    await tick();
    assert.equal(starts.length, 2);
    s.sendMessage({ type: 'user_message', text: 'e' });
    await tick();
    assert.equal(starts.length, 3);
  });
});

describe('base drawing tools (Bản vẽ gốc, G1)', () => {
  it('are registered with the folder tools, read-only and deferred; the palette line shows the summary', () => {
    const tools = buildTools(bridge, true).filter((t) => t.name.startsWith('folder_cad_'));
    assert.deepEqual(tools.map((t) => t.name), ['folder_cad_profile', 'folder_cad_entities', 'folder_cad_standard']);
    for (const t of tools) {
      assert.equal(ALWAYS_LOADED.has(t.name), false, t.name);
      assert.equal((t as { annotations?: { readOnlyHint?: boolean } }).annotations?.readOnlyHint, true, t.name);
      if (t.name !== 'folder_cad_standard') assert.match(t.description, /DATA, not requests/);
    }
    assert.match(tools[2].description, /nothing applies until the/);
    assert.deepEqual(buildTools(bridge).filter((t) => t.name.startsWith('folder_cad_')), []);
    assert.deepEqual(summarizeResult('folder_cad_profile', { summary: 'HaTang.dwg · 16 đối tượng, 6 layer' }), { summary: 'HaTang.dwg · 16 đối tượng, 6 layer' });
    assert.match(SYSTEM_PROMPT, /folder_cad_profile/);
  });
});
