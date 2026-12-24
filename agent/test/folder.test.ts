/** "Thư mục làm việc": the folder tools exist only in a chat with a folder, are read-only and deferred; a change restarts Claude. */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import type { SDKMessage, SDKUserMessage } from '@anthropic-ai/claude-agent-sdk';
import { AgentSession, type QueryFn } from '../src/agent/session.js';
import { summarizeResult } from '../src/agent/content.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';
import { ALWAYS_LOADED } from '../src/tools/core.js';
import { buildTools } from '../src/tools/index.js';
import { VERIFY_CODES } from '../src/tools/verify.js';
import { z } from 'zod';
import { toFolderReadResult } from '../src/tools/folder.js';

const bridge = { call: async () => ({ id: 'x', ok: true as const, result: {} }), status: () => {} };
const FOLDER = ['folder_list', 'folder_read', 'folder_review', 'folder_search', 'folder_outline', 'propose_rule_set', 'confirm_rule_deviation', 'folder_cad_profile', 'folder_cad_entities', 'folder_cad_standard', 'attach_base_drawing', 'propose_project_note'];

describe('work folder tools', () => {
  it('are registered only with a folder, read-only, deferred', () => {
    assert.deepEqual(buildTools(bridge).filter((t) => FOLDER.includes(t.name)), []);
    const tools = buildTools(bridge, true).filter((t) => FOLDER.includes(t.name));
    assert.deepEqual(tools.map((t) => t.name), FOLDER);
    for (const t of tools) {
      assert.equal(ALWAYS_LOADED.has(t.name), false, t.name);
      // attach_base_drawing changes the OPEN drawing (adds the overlay); it never writes the base file
      assert.equal((t as { annotations?: { readOnlyHint?: boolean } }).annotations?.readOnlyHint, t.name !== 'attach_base_drawing', t.name);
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

describe('base drawing as overlay (Bản vẽ gốc, G3)', () => {
  it('attach writes, list reads; snap and verify know base objects', () => {
    const tools = buildTools(bridge, true);
    const attach = tools.find((t) => t.name === 'attach_base_drawing')!;
    const list = tools.find((t) => t.name === 'list_base_entities')!;
    assert.equal((attach as { annotations?: { readOnlyHint?: boolean } }).annotations?.readOnlyHint, false);
    assert.equal((list as { annotations?: { readOnlyHint?: boolean } }).annotations?.readOnlyHint, true);
    assert.match(attach.description, /never changed/);
    assert.deepEqual(buildTools(bridge).filter((t) => t.name === 'attach_base_drawing'), []);
    assert.ok(buildTools(bridge).some((t) => t.name === 'list_base_entities'));   // any attached xref, with or without a project
    const snap = buildTools(bridge).find((t) => t.name === 'get_snap_points')!;
    const schema = z.object(snap.inputSchema as z.ZodRawShape);
    assert.equal(schema.safeParse({ handles: ['2F1A', 'HaTang|2F1A'] }).success, true);
    assert.equal(schema.safeParse({ handles: ['Ha|Tang'] }).success, false);
    assert.ok((VERIFY_CODES as readonly string[]).includes('OUT_OF_BASE'));
    assert.match(SYSTEM_PROMPT, /attach_base_drawing/);
  });

  it('the folder-only tools Claude gets are exactly the ones the plugin registers from its folder-only lists', () => {
    const plugin = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..', 'plugin', 'ClaudeCAD.Plugin');
    const names = (file: string, field: string) => {
      const src = fs.readFileSync(path.join(plugin, file), 'utf8');
      const m = src.match(new RegExp(field + '\\s*=\\s*\\{([^}]*)\\}'));
      assert.ok(m, field);
      return [...m![1]!.matchAll(/"([a-z_]+)"/g)].map((x) => x[1]!);
    };
    const cs = [...names('Core/FolderTools.cs', 'Names'), ...names('Drawing/BaseDrawingTools.cs', 'FolderOnlyTools'), ...names('Core/SharedNotes.cs', 'ProjectTools')].sort();
    const withFolder = new Set(buildTools(bridge, true).map((t) => t.name));
    const without = new Set(buildTools(bridge).map((t) => t.name));
    const ts = [...withFolder].filter((n) => !without.has(n)).sort();
    assert.deepEqual(ts, cs);
  });
});

it('the shared project notes reach Claude with their place in the priority order', async () => {
  const { toSdkUserMessage } = await import('../src/agent/content.js');
  const text = (context: unknown) => JSON.stringify(toSdkUserMessage(parsePluginMessage({ type: 'user_message', text: 'x', context }) as never));
  assert.match(text({ shared_notes: '- Lưới trục 6×4' }), /project rules > base drawing standard > these notes[\s\S]*Lưới trục 6×4/);
  assert.doesNotMatch(text({ shared_notes: ' ' }), /ghi chú chung/);
  assert.doesNotMatch(text({ shared_notes: 3 }), /ghi chú chung/);
});
