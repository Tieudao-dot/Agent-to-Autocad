import { z } from 'zod';
import { entityFilter } from './query.js';
import { cadTool, handle, handles, point, points, type AnyTool, type ToolBridge } from './common.js';

/** 2D editing tools, round 1 of docs/ke-hoach-nang-cap-tool-2d.md. Grouped by "kind" to keep the tool list small. */
export function editTools(b: ToolBridge): AnyTool[] {
  return [
    cadTool(b, 'edit_geometry',
      'STRETCH / BREAK / LENGTHEN / ALIGN. stretch: crossing window + displacement; what is fully inside moves, ends / vertices / dim ' +
        'points inside move (optional handles limit it). break: handle + point (split), + point2 (remove the part between; closed curves: ' +
        'counter-clockwise). lengthen: handle (line, arc, open polyline) + mode + value at the end nearest point (default: the end). align: ' +
        'handles + source_points → target_points (1 or 2 pairs; 2 pairs also rotate, scale=true also scales).',
      {
        kind: z.enum(['stretch', 'break', 'lengthen', 'align']),
        handles: handles.optional(),
        handle: handle.optional(),
        window: z.object({ p1: point, p2: point }).optional(),
        displacement: point.optional(),
        point: point.optional(),
        point2: point.optional(),
        mode: z.enum(['delta', 'total', 'percent']).optional(),
        value: z.number().optional().describe('mm (delta, total) or %.'),
        source_points: points(1).max(2).optional(),
        target_points: points(1).max(2).optional(),
        scale: z.boolean().optional(),
      }),

    cadTool(b, 'match_properties',
      'MATCHPROP: copy properties of source to handles (default all; text = style + height, dimension = dim style, hatch = pattern).',
      {
        source: handle,
        handles,
        properties: z.array(z.enum(['layer', 'color', 'linetype', 'lineweight', 'linetype_scale', 'text', 'dimension', 'hatch'])).optional(),
      }),

    cadTool(b, 'set_draw_order',
      'DRAWORDER: front / back, or above / below target. E.g. hatches and wipeouts behind texts.',
      { handles, kind: z.enum(['front', 'back', 'above', 'below']), target: handle.optional() }),

    cadTool(b, 'overkill_entities',
      'OVERKILL: erase exact duplicates and zero-length lines, merge overlapping collinear lines of one layer. Give handles, or layers ' +
        '(+ types); erasing by layer needs the user\'s confirmation first. Returns {checked, erased, merged_runs}.',
      { handles: handles.optional(), layers: entityFilter.layers, types: entityFilter.types, tolerance: z.number().positive().optional() }),
  ];
}
