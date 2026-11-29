import { z } from 'zod';
import { cadTool, entityProps, handle, handles, point, points, type AnyTool, type ToolBridge } from './common.js';

/** Annotation extras, divide / measure, groups / regions, file import: round 3 of docs/ke-hoach-nang-cap-tool-2d.md. */
export function extraTools(b: ToolBridge): AnyTool[] {
  return [
    cadTool(b, 'add_annotation_extra',
      'arc_length: dimension of an ARC (handle, position). center_mark: cross + centre lines on circles / arcs (handles). area_field: ' +
        'MText "S = … m²" whose field follows the area of a closed object (handle). numbering: prefix + start, step… at points or at the ' +
        'centres of handles (rooms, columns). Heights follow the skill × print scale.',
      {
        kind: z.enum(['arc_length', 'center_mark', 'area_field', 'numbering']),
        handle: handle.optional(),
        handles: handles.optional(),
        points: points(1).optional(),
        position: point.optional(),
        prefix: z.string().optional(),
        start: z.number().int().optional(),
        step: z.number().int().optional(),
        order: z.enum(['as_given', 'left_to_right', 'top_to_bottom']).optional(),
        decimals: z.number().int().min(0).max(6).optional(),
        height: z.number().positive().optional(),
        layer: entityProps.layer,
      }),

    cadTool(b, 'divide_curve',
      'DIVIDE / MEASURE: points (or a block, aligned with the curve) along a line, arc, circle, polyline or spline. kind divide: value = ' +
        'number of parts; measure: value = length between marks from the start.',
      {
        handle,
        kind: z.enum(['divide', 'measure']),
        value: z.number().positive(),
        block: z.string().optional(),
        align: z.boolean().optional().describe('Rotate the block along the curve, default true.'),
        layer: entityProps.layer,
      }),

    cadTool(b, 'combine_entities',
      'kind group (handles, name?) / ungroup (name); region: regions from closed curves (keep_sources default true); union / subtract / ' +
        'intersect: regions (handles, the first is the base; the others are consumed). Returns area_m2 for regions.',
      {
        kind: z.enum(['group', 'ungroup', 'region', 'union', 'subtract', 'intersect']),
        handles: handles.optional(),
        name: z.string().optional(),
        keep_sources: z.boolean().optional(),
      }),

    cadTool(b, 'import_file',
      'A file the user named (full path). points: .csv / .txt / .xlsx table (columns x / y / z / name by header), swap_xy for VN-2000, ' +
        '(value − origin) × scale, draw points | polyline | block, labels. image: raster at position, width. drawing: .dwg / .dxf as a ' +
        'block at position (explode=true for its objects).',
      {
        kind: z.enum(['points', 'image', 'drawing']),
        path: z.string().min(3),
        position: point.optional(),
        draw: z.enum(['points', 'polyline', 'block']).optional(),
        block: z.string().optional(),
        swap_xy: z.boolean().optional(),
        scale: z.number().positive().optional(),
        origin: point.optional(),
        labels: z.boolean().optional(),
        closed: z.boolean().optional(),
        width: z.number().positive().optional(),
        explode: z.boolean().optional(),
        layer: entityProps.layer,
      }),
  ];
}
