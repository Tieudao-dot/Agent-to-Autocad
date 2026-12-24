/**
 * P3 of docs/ke-hoach-giam-token-tool.md: only the core tools are sent with every request; the others are deferred
 * and loaded with ToolSearch. The core must hold what the turn flows call by themselves, and stay small.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { z } from 'zod';
import { toolSearchEnv } from '../src/agent/session.js';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { ALWAYS_LOADED, TOOL_SEARCH } from '../src/tools/core.js';
import { buildTools } from '../src/tools/index.js';
import { interactionTools } from '../src/tools/interaction.js';

const cad = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
const cards = interactionTools(() => {});
const all = [...cad, ...cards];
const alwaysLoad = (t: (typeof all)[number]) => (t as { _meta?: Record<string, unknown> })._meta?.['anthropic/alwaysLoad'] === true;
const chars = (list: typeof all) =>
  list.reduce((n, t) => n + JSON.stringify(z.toJSONSchema(z.object(t.inputSchema as z.ZodRawShape))).length + t.description.length, 0);

describe('deferred tools (P3)', () => {
  it('every core name is a real tool, and exactly the core tools are always loaded', () => {
    const names = new Set(all.map((t) => t.name));
    for (const n of ALWAYS_LOADED) assert.ok(names.has(n), `core tool ${n} does not exist`);
    for (const t of all) assert.equal(alwaysLoad(t), ALWAYS_LOADED.has(t.name), t.name);
  });

  it('the flows that call tools by themselves find them loaded', () => {
    // Stop hook → verify_drawing; plan / confirmation / progress / next-step cards; batches; reading first
    for (const n of ['verify_drawing', 'set_chat_standard', 'batch_execute', 'get_drawing_info', 'list_layers', 'undo_last_turn', 'capture_view'])
      assert.ok(ALWAYS_LOADED.has(n), n);
    for (const t of cards) assert.ok(alwaysLoad(t), `card tool ${t.name}`);
  });

  it('the core stays small and most tools are deferred', () => {
    const core = all.filter((t) => ALWAYS_LOADED.has(t.name));
    const deferred = all.filter((t) => !ALWAYS_LOADED.has(t.name));
    assert.ok(chars(core) < 40_000, `core is ${chars(core)} characters`);
    assert.ok(deferred.length >= 70, `${deferred.length} deferred`);
  });

  it('tool search is on unless CLAUDECAD_TOOL_SEARCH=0', () => {
    assert.equal(toolSearchEnv({}), 'true');
    assert.equal(toolSearchEnv({ CLAUDECAD_TOOL_SEARCH: '1' }), 'true');
    assert.equal(toolSearchEnv({ CLAUDECAD_TOOL_SEARCH: '0' }), 'false');
    assert.equal(TOOL_SEARCH, 'ToolSearch');
  });

  it('the system prompt says how to load a deferred tool, also for batch_execute', () => {
    const s = SYSTEM_PROMPT.slice(SYSTEM_PROMPT.indexOf('# Loading more tools'), SYSTEM_PROMPT.indexOf('# Parameter conventions'));
    assert.ok(s.length > 0, 'missing "# Loading more tools"');
    assert.match(s, /ToolSearch "select:mcp__claudecad__/);
    assert.match(s, /batch_execute/);
    assert.match(s, /ONE call/);
  });

  it('every tool a sample skill names exists (deferred ones are loaded by name)', () => {
    const here = path.dirname(fileURLToPath(import.meta.url));
    const skillsDir = path.resolve(here, '..', '..', '..', 'skills');
    const names = new Set(all.map((t) => t.name));
    for (const skill of ['ve-kien-truc', 've-mep', 've-ha-tang', 'kiem-tra-cau-truc-ban-ve', 'test-ve-kien-truc', 'test-ve-mep', 'test-ve-ha-tang', 'quy-trinh-shop']) {
      const md = fs.readFileSync(path.join(skillsDir, skill, 'SKILL.md'), 'utf8');
      const used = [...md.matchAll(/`([a-z]+_[a-z0-9_]+)`/g)].map((m) => m[1]!).filter((n) => /^(draw|add|create|set|get|list|insert|verify|batch|edit|capture|offset|trim|move|copy|erase|measure|import|divide)_/.test(n));
      for (const n of used) assert.ok(names.has(n), `${skill} names ${n}`);
    }
  });
});
