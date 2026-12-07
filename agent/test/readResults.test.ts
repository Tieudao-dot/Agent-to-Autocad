/**
 * T4 of docs/ke-hoach-giam-token-dot-4.md: the reading tools return shorter results. What Claude is told must match:
 * a default page of 50, rounded numbers (exact ones from get_entity), the largest 30 layers with a way to get all.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { z } from 'zod';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { buildTools } from '../src/tools/index.js';

const tools = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
const tool = (n: string) => tools.find((t) => t.name === n)!;
const schema = (n: string) => z.object(tool(n).inputSchema as z.ZodRawShape);

describe('shorter reading results (T4)', () => {
  it('list_entities: default page 50, still up to 2000 with offset, rounded numbers explained', () => {
    const d = tool('list_entities').description;
    assert.match(d, /Default limit 50 \(max 2000\)/);
    assert.match(d, /rounded to 0\.1/);
    assert.match(d, /get_entity/);
    assert.equal(schema('list_entities').safeParse({ limit: 2000, offset: 50 }).success, true);
    assert.equal(schema('list_entities').safeParse({ limit: 2001 }).success, false);
  });

  it('count_entities can still give every layer; get_drawing_info says its table is cut', () => {
    assert.equal(schema('count_entities').safeParse({ all_layers: true }).success, true);
    assert.match(tool('count_entities').description, /30 largest layers/);
    assert.match(tool('get_drawing_info').description, /30 largest layers/);
    assert.match(tool('list_layers').description, /default are left out/);
    assert.match(tool('list_block_defs').description, /0 = unused/);
  });

  it('nothing still promises the old default of 200', () => {
    for (const t of tools) assert.doesNotMatch(t.description, /limit 200/, t.name);
    assert.doesNotMatch(SYSTEM_PROMPT, /limit 200|default 200/);
    const here = path.dirname(fileURLToPath(import.meta.url));
    const skills = path.resolve(here, '..', '..', '..', 'skills');
    for (const s of fs.readdirSync(skills)) {
      const f = path.join(skills, s, 'SKILL.md');
      if (fs.existsSync(f)) assert.doesNotMatch(fs.readFileSync(f, 'utf8'), /limit(?: mặc định)? 200/, s);
    }
  });

  it('the audit skill asks count_entities for every layer where it compares layers', () => {
    const here = path.dirname(fileURLToPath(import.meta.url));
    const md = fs.readFileSync(path.resolve(here, '..', '..', '..', 'skills', 'kiem-tra-cau-truc-ban-ve', 'SKILL.md'), 'utf8');
    assert.match(md, /count_entities` với `all_layers: true`/);
    assert.match(md, /by_layer_more/);
  });
});
