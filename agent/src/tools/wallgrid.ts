import { z } from 'zod';
import { cadTool, entityProps, handles, point, points, type AnyTool, type ToolBridge } from './common.js';

/** Double-line walls and grid axes, round 2 of docs/ke-hoach-nang-cap-tool-2d.md. */
export function wallGridTools(b: ToolBridge): AnyTool[] {
  return [
    cadTool(b, 'draw_wall',
      'Double-line walls of a thickness from their paths (centre lines, or faces with justify). Many runs in one call; corners are mitred, ' +
        'T / L / X junctions are cleaned automatically. Result: closed polylines (outer and inner faces). Cut openings afterwards with ' +
        'trim_entities. Returns {"handles"}.',
      {
        thickness: z.number().positive(),
        walls: z.array(z.object({ points: points(2), closed: z.boolean().optional(), thickness: z.number().positive().optional() })).optional(),
        path_handles: handles.optional().describe('Existing lines / polylines to use as wall paths.'),
        justify: z.enum(['center', 'left', 'right']).optional().describe('Where the wall lies relative to its path; default center.'),
        layer: entityProps.layer,
      }),

    cadTool(b, 'draw_grid',
      'Grid axes with bubbles: vertical axes 1, 2, 3… at x_spacings, horizontal axes A, B, C… (no I, O) at y_spacings, from origin. ' +
        'Defaults follow the print scale (bubble 8 mm, text 3.5 mm, overhang 15 mm on paper) and the skill\'s axis layers. Returns ' +
        '{"handles", "axes": [{label, line, bubbles}]}.',
      {
        origin: point,
        x_spacings: z.array(z.number().positive()).min(1),
        y_spacings: z.array(z.number().positive()).min(1),
        bubbles: z.enum(['start', 'end', 'both', 'none']).optional(),
        x_labels: z.array(z.string()).optional(),
        y_labels: z.array(z.string()).optional(),
        bubble_diameter: z.number().positive().optional(),
        text_height: z.number().positive().optional(),
        extend: z.number().min(0).optional(),
        layer: entityProps.layer,
        tag_layer: z.string().optional(),
      }),
  ];
}
