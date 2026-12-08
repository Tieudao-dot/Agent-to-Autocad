/**
 * Việc A of docs/ke-hoach-giam-token-dot-4.md §10: Claude's copy of a result does not repeat the handles Claude
 * just sent; new handles and different subsets stay, and the palette / turn records still get the full result.
 */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { resultForClaude, toCallToolResult } from '../src/tools/common.js';
import { buildTools } from '../src/tools/index.js';

const hs = (n: number) => Array.from({ length: n }, (_, i) => (0x2a0 + i).toString(16).toUpperCase());

describe('modify results do not repeat the given handles (việc A)', () => {
  it('edit_text / set_entity_props / erase / move: a count instead of the list', () => {
    const given = hs(180);
    assert.deepEqual(resultForClaude('edit_text', { handles: given, height: 350 }, { count: 180, handles: given }), { count: 180 });
    assert.deepEqual(resultForClaude('erase_entities', { handles: given }, { erased: 180, handles: given }), { erased: 180 });
    // case and order do not matter; a result without a count gets one
    const lower = given.map((h) => h.toLowerCase()).reverse();
    assert.deepEqual(resultForClaude('reset_dynamic_block', { handles: lower }, { handles: given }), { count: 180 });
    assert.deepEqual(resultForClaude('edit_text', { handles: hs(2), find: 'a', replace: 'b' }, { count: 2, handles: hs(2), replacements: 3 }), { count: 2, replacements: 3 });
  });

  it('new handles, a different subset and calls without handles[] are kept as they are', () => {
    const copy = { handles: ['900', '901'], copies: [['900', '901']] };
    assert.equal(resultForClaude('copy_entities', { handles: hs(2), from: [0, 0], to: [1, 1] }, copy), copy);
    const join = { handles: [hs(3)[0]], joined: 3, not_joined: [] };
    assert.equal(resultForClaude('join_entities', { handles: hs(3) }, join), join); // the polyline is one of them
    const explode = { handles: ['A00', 'A01', 'A02'] };
    assert.equal(resultForClaude('explode_entities', { handles: hs(1) }, explode), explode);
    const line = { handles: ['2A0'] };
    assert.equal(resultForClaude('draw_line', { start: [0, 0], end: [1, 0] }, line), line);
    const one = { handles: ['2A0'], replacements: 1 };
    assert.equal(resultForClaude('edit_text', { handle: '2A0', text: 'x' }, one), one);
  });

  it('batch_execute: each call the same way, the top-level list rebuilt from what is left', () => {
    const params = {
      calls: [
        { tool: 'draw_line', params: { start: [0, 0], end: [1, 0] } },
        { tool: 'set_entity_props', params: { handles: hs(3), layer: 'A' } },
        { tool: 'erase_entities', params: { handles: ['FFF'] } },
      ],
    };
    const result = {
      ok_count: 2,
      error_count: 1,
      handles: ['B00', ...hs(3)],
      results: [
        { index: 0, tool: 'draw_line', ok: true, result: { handles: ['B00'] } },
        { index: 1, tool: 'set_entity_props', ok: true, result: { count: 3, handles: hs(3) } },
        { index: 2, tool: 'erase_entities', ok: false, error: { code: 'NOT_FOUND', message: 'FFF' } },
      ],
    };
    const out = resultForClaude('batch_execute', params, result) as typeof result;
    assert.deepEqual(out.handles, ['B00']);
    assert.deepEqual(out.results[1]!.result, { count: 3 });
    assert.equal(out.results[0], result.results[0]);
    assert.equal(out.results[2], result.results[2]); // the failing call still names its handle
    assert.deepEqual(result.handles, ['B00', ...hs(3)]); // the plugin's own result is not changed
    const onlyModify = resultForClaude('batch_execute', { calls: [params.calls[1]] }, { ok_count: 1, error_count: 0, handles: hs(3), results: [{ ...result.results[1]!, index: 0 }] });
    assert.equal('handles' in (onlyModify as object), false);
  });

  it('the tool sends Claude the short form, the palette still gets every handle', async () => {
    const given = hs(5);
    const statuses: Array<{ handles?: string[] }> = [];
    const tools = buildTools({
      call: async () => ({ id: 'x', ok: true, result: { count: 5, handles: given } }),
      status: (_t, state, extra) => {
        if (state === 'done') statuses.push(extra ?? {});
      },
    });
    const t = tools.find((x) => x.name === 'set_entity_props')!;
    const r = (await t.handler({ handles: given, layer: 'A' }, {})) as { content: Array<{ text: string }> };
    assert.deepEqual(JSON.parse(r.content[0]!.text), { count: 5 });
    assert.deepEqual(statuses[0]!.handles, given);
    // errors are unchanged
    assert.match(toCallToolResult({ id: 'x', ok: false, error: { code: 'NOT_FOUND', message: 'Handle 2A0 not found.' } }, 'erase_entities', { handles: ['2A0'] }).content[0]!.text, /NOT_FOUND/);
  });
});
