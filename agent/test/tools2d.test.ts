/**
 * 2D tools upgrade (docs/ke-hoach-nang-cap-tool-2d.md): schemas of the new tools / kinds / parameters, the
 * confirmation gate for the ones that change existing objects, and a ceiling on the size of the tool list.
 */
import assert from 'node:assert/strict';
import { describe, it } from 'node:test';
import { z } from 'zod';
import { affectedCount } from '../src/agent/confirmation.js';
import { buildTools } from '../src/tools/index.js';

const tools = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
const schemaOf = (name: string) => {
  const t = tools.find((x) => x.name === name);
  assert.ok(t, `missing tool ${name}`);
  return z.object(t.inputSchema as z.ZodRawShape);
};
const ok = (name: string, args: unknown) => assert.equal(schemaOf(name).safeParse(args).success, true, `${name} ${JSON.stringify(args)}`);
const bad = (name: string, args: unknown) => assert.equal(schemaOf(name).safeParse(args).success, false, `${name} ${JSON.stringify(args)}`);

/** Characters Claude receives for the whole tool list (descriptions + JSON schemas), every turn. */
export function toolListChars(): number {
  let n = 0;
  for (const t of tools) n += JSON.stringify(z.toJSONSchema(z.object(t.inputSchema as z.ZodRawShape))).length + t.description.length;
  return n;
}

describe('round 1: edit tools', () => {
  it('edit_geometry accepts each kind', () => {
    ok('edit_geometry', { kind: 'stretch', window: { p1: [0, 0], p2: [100, 100] }, displacement: [500, 0] });
    ok('edit_geometry', { kind: 'break', handle: '2A', point: [100, 0], point2: [300, 0] });
    ok('edit_geometry', { kind: 'lengthen', handle: '2A', mode: 'delta', value: 500, point: { snap: 'end', of: '2A', near: [0, 0] } });
    ok('edit_geometry', { kind: 'align', handles: ['2A'], source_points: [[0, 0], [1, 0]], target_points: [[5, 5], [5, 6]], scale: true });
    bad('edit_geometry', { kind: 'twist', handle: '2A' });
    bad('edit_geometry', { kind: 'align', handles: ['2A'], source_points: [[0, 0], [1, 0], [2, 0]] });
  });

  it('match_properties, set_draw_order, overkill_entities', () => {
    ok('match_properties', { source: '2A', handles: ['2B'], properties: ['layer', 'text'] });
    bad('match_properties', { source: '2A', handles: ['2B'], properties: ['size'] });
    ok('set_draw_order', { handles: ['2B'], kind: 'below', target: '2A' });
    bad('set_draw_order', { handles: ['2B'], kind: 'middle' });
    ok('overkill_entities', { layers: ['A-WALL'] });
    ok('overkill_entities', { handles: ['2A', '2B'], tolerance: 0.5 });
  });

  it('draw_hatch takes points inside closed areas', () => {
    ok('draw_hatch', { pattern: 'ANSI31', scale: 20, inside_points: [[2000, 3000]], keep_boundary: true });
  });

  it('the entity filter selects by block name and text content', () => {
    ok('list_entities', { blocks: ['CUA-*'] });
    ok('count_entities', { text_contains: 'WC', layers: ['A-TEXT'] });
  });

  it('undo_last_turn undoes up to 10 turns', () => {
    ok('undo_last_turn', {});
    ok('undo_last_turn', { turns: 3 });
    bad('undo_last_turn', { turns: 0 });
    bad('undo_last_turn', { turns: 11 });
  });

  it('changing existing objects goes through the confirmation count', () => {
    assert.equal(affectedCount('edit_geometry', { kind: 'stretch', handles: ['1', '2', '3'] }), 3);
    assert.equal(affectedCount('edit_geometry', { kind: 'break', handle: '1' }), 1);
    assert.equal(affectedCount('match_properties', { source: '1', handles: ['2', '3'] }), 2);
    assert.equal(affectedCount('overkill_entities', { handles: ['2', '3'] }), 2);
  });
});

describe('round 2: walls and grid', () => {
  it('draw_wall takes runs or existing paths', () => {
    ok('draw_wall', { thickness: 220, walls: [{ points: [[0, 0], [4000, 0], [4000, 3000]] }, { points: [[2000, 0], [2000, 3000]], thickness: 110 }] });
    ok('draw_wall', { thickness: 220, walls: [{ points: [[0, 0], [4000, 0], [4000, 3000], [0, 3000]], closed: true }], justify: 'left', layer: 'A-WALL' });
    ok('draw_wall', { thickness: 110, path_handles: ['2A', '2B'] });
    bad('draw_wall', { walls: [{ points: [[0, 0], [1, 0]] }] }); // thickness is required
    bad('draw_wall', { thickness: 220, walls: [{ points: [[0, 0]] }] });
  });

  it('draw_grid takes spacings and optional labels', () => {
    ok('draw_grid', { origin: [0, 0], x_spacings: [4000, 4000], y_spacings: [6000] });
    ok('draw_grid', { origin: { snap: 'end', of: '2A', near: [0, 0] }, x_spacings: [3600], y_spacings: [4200], bubbles: 'both', x_labels: ['1', '2'], y_labels: ['A', 'B'] });
    bad('draw_grid', { origin: [0, 0], x_spacings: [], y_spacings: [6000] });
  });
});

describe('round 3: annotation extras, divide, regions, import', () => {
  it('add_annotation_extra kinds', () => {
    ok('add_annotation_extra', { kind: 'arc_length', handle: '2A', position: [100, 100] });
    ok('add_annotation_extra', { kind: 'center_mark', handles: ['2A', '2B'], size: 250 });
    ok('add_annotation_extra', { kind: 'area_field', handle: '2C', prefix: 'S = ', decimals: 2 });
    ok('add_annotation_extra', { kind: 'numbering', handles: ['2C', '2D'], prefix: 'P.', start: 101, order: 'left_to_right' });
    bad('add_annotation_extra', { kind: 'leader' });
  });

  it('dimensions take a tolerance', () => {
    ok('add_dim_linear', { p1: [0, 0], p2: [1000, 0], dim_line_point: [500, -500], tolerance: { upper: 0.5, lower: 0.2 } });
  });

  it('divide_curve, combine_entities, import_file', () => {
    ok('divide_curve', { handle: '2A', kind: 'divide', value: 5, block: 'COT' });
    ok('divide_curve', { handle: '2A', kind: 'measure', value: 1200 });
    ok('combine_entities', { kind: 'group', handles: ['2A', '2B'], name: 'PHONG-1' });
    ok('combine_entities', { kind: 'subtract', handles: ['2A', '2B'] });
    ok('import_file', { kind: 'points', path: 'D:\\toa-do.xlsx', swap_xy: true, scale: 1000, draw: 'polyline', labels: true });
    ok('import_file', { kind: 'image', path: 'D:\\anh.png', position: [0, 0], width: 5000 });
    ok('import_file', { kind: 'drawing', path: 'D:\\mau.dwg', position: [0, 0], explode: true });
    bad('import_file', { kind: 'pdf', path: 'D:\\a.pdf' });
  });

  it('consuming regions or source curves is counted for the confirmation', () => {
    assert.equal(affectedCount('combine_entities', { kind: 'subtract', handles: ['1', '2', '3'] }), 3);
    assert.equal(affectedCount('combine_entities', { kind: 'region', handles: ['1'], keep_sources: false }), 1);
    assert.equal(affectedCount('combine_entities', { kind: 'group', handles: ['1', '2'] }), 0);
  });
});

describe('tool list size', () => {
  // 135 000 until 0.9.12 (full); 100 000 since the shared schemas were compacted (docs/ke-hoach-giam-token-tool.md, P1):
  // about 20 more tools of average size fit. Raise it there first, with the reason.
  it('stays under the budget of docs/ke-hoach-giam-token-tool.md', () => {
    const n = toolListChars();
    assert.ok(n < 100_000, `tool list is ${n} characters`);
  });
});
