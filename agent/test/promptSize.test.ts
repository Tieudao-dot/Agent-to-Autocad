/**
 * P1 of docs/ke-hoach-giam-token-tool.md: the schemas every tool repeats (point, layer / color / linetype /
 * lineweight / layout, handles, angles) carry no long descriptions; the system prompt explains them once.
 * The tools must still accept and check exactly what they did before.
 */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { z } from 'zod';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';
import { buildTools } from '../src/tools/index.js';

const tools = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
const schemaOf = (name: string) => {
  const t = tools.find((x) => x.name === name);
  assert.ok(t, `missing tool ${name}`);
  return z.object(t.inputSchema as z.ZodRawShape);
};
const jsonOf = (name: string) => z.toJSONSchema(schemaOf(name)) as { properties: Record<string, Record<string, unknown>> };
const ok = (name: string, args: unknown) => assert.equal(schemaOf(name).safeParse(args).success, true, `${name} ${JSON.stringify(args)}`);
const bad = (name: string, args: unknown) => assert.equal(schemaOf(name).safeParse(args).success, false, `${name} ${JSON.stringify(args)}`);

describe('compact shared schemas (P1)', () => {
  it('drawing tools still take layer / color / linetype / lineweight / layout (as many as before)', () => {
    const count = (k: string) => tools.filter((t) => k in (t.inputSchema as Record<string, unknown>)).length;
    // counts measured on 0.9.12 before the change
    assert.ok(count('layer') >= 35, `layer: ${count('layer')}`);
    assert.ok(count('color') >= 34, `color: ${count('color')}`);
    assert.ok(count('linetype') >= 31 && count('lineweight') >= 31 && count('layout') >= 32);
    ok('draw_line', { start: [0, 0], end: [1000, 0], layer: 'A-WALL', color: 1, linetype: 'DASHED', lineweight: 0.25, layout: 'A3' });
    ok('draw_line', { start: [0, 0], end: [1000, 0], color: 'bylayer', lineweight: 'bylayer' });
    bad('draw_line', { start: [0, 0], end: [1000, 0], color: 300 });
    bad('draw_line', { start: [0, 0], end: [1000, 0], lineweight: 'thick' });
  });

  it('points are still checked: [x, y] / [x, y, z] or a snap reference, nothing else', () => {
    ok('draw_line', { start: [0, 0, 0], end: { snap: 'end', of: '2A', near: [10, 0] } });
    bad('draw_line', { start: '100,200', end: [0, 0] });
    bad('draw_line', { start: [100], end: [0, 0] });
    bad('draw_line', { start: { of: '2A' }, end: [0, 0] });
    bad('draw_line', { end: [0, 0] });
    ok('draw_polyline', { vertices: [[0, 0], { snap: 'mid', of: '2A' }, [10, 10]] });
    bad('draw_polyline', { vertices: [[0, 0], 'x'] });
    bad('erase_entities', { handles: ['XYZ'] });
  });

  it('the repeated parts stay small in the JSON schema Claude receives', () => {
    const ray = jsonOf('draw_ray').properties;
    assert.deepEqual(ray.base, { description: '[x,y] or snap' });
    for (const k of ['layer', 'color', 'linetype', 'lineweight', 'layout']) assert.equal(ray[k]?.description, undefined, k);
  });

  it('the system prompt explains them once', () => {
    const s = SYSTEM_PROMPT.slice(SYSTEM_PROMPT.indexOf('# Parameter conventions'), SYSTEM_PROMPT.indexOf('# Snapping'));
    assert.ok(s.length > 0, 'missing "# Parameter conventions"');
    for (const w of ['[x, y]', 'snap reference', 'Handles', 'counter-clockwise', 'create_layer', '1 red', '7 white/black', 'bylayer', 'CONTINUOUS', 'lineweight', 'layout']) {
      assert.ok(s.includes(w), `conventions do not mention ${w}`);
    }
  });
});

describe('check_updates (v0.9.14, docs/ke-hoach-kiem-tra-cap-nhat.md)', () => {
  it('is a read-only tool without parameters and a short description', () => {
    const t = tools.find((x) => x.name === 'check_updates') as unknown as { description: string; inputSchema: object; annotations?: { readOnlyHint?: boolean } };
    assert.ok(t, 'missing check_updates');
    assert.deepEqual(Object.keys(t.inputSchema), []);
    assert.equal(t.annotations?.readOnlyHint, true);
    assert.ok(t.description.length <= 300, `description ${t.description.length} chars`);
    assert.match(t.description, /say/);
    assert.match(t.description, /no link/);
  });
});
