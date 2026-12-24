import { z } from 'zod';
import { cadTool, entityProps, handle, handles, point, type AnyTool, type ToolBridge } from './common.js';

/** Shop drawing sets (docs/ke-hoach-ve-shop.md, 4a and 5): title blocks, index and quantity tables, numbering, Excel. */
export function shopTools(b: ToolBridge): AnyTool[] {
  return [
    cadTool(b, 'update_sheet',
      'Edit the title block of a sheet: set = {field or attribute tag: text}, fields number | name | scale | date | revision | project | drawn | checked. ' +
        'Finds the title block of the layout; several on it: pass handle. rename_tab renames the layout tab. Sheet index tables made by shop_table are updated too.',
      {
        layout: z.string().optional().describe('Default: current layout.'),
        handle: handle.optional(),
        set: z.record(z.string(), z.string()),
        rename_tab: z.string().min(1).optional(),
      }),

    cadTool(b, 'shop_table',
      'Tables computed by the plugin, never by you: kind "sheets" = drawing index (project list + the open file), "quantities" = count / length (m) / area (m²) ' +
        'of what is really in the drawing. to "answer" (default) only returns it, "drawing" inserts a table at position; refresh: true recomputes every table inserted before ' +
        '(keeps place and column widths). No groups = count every block name. Report the notes (hidden objects, xrefs not counted, hatch + outline). ' +
        'Excel: export_excel afterwards.',
      {
        kind: z.enum(['sheets', 'quantities']).optional(),
        to: z.enum(['answer', 'drawing']).optional(),
        refresh: z.boolean().optional(),
        title: z.string().optional(),
        groups: z.array(z.object({
          name: z.string(),
          measure: z.enum(['count', 'length', 'area']),
          layers: z.array(z.string()).optional(),
          blocks: z.array(z.string()).optional(),
          types: z.array(z.string()).optional().describe('e.g. "POLYLINE", "HATCH", "INSERT".'),
          text: z.string().optional().describe('Text or attribute value.'),
          split: z.string().optional().describe('One row per "block", "layer" or value of this attribute tag.'),
        })).max(60).optional().describe('Rows of a quantity table; layers / blocks / types / text take * wildcards, all given ones must match.'),
        xrefs: z.boolean().optional().describe('Also count inside xrefs.'),
        nested: z.boolean().optional().describe('Also count inside blocks.'),
        hidden: z.boolean().optional().describe('Also count hidden objects and off / frozen layers.'),
        unit_mm: z.number().positive().optional().describe('mm per drawing unit, only when the drawing has no unit and the user told you.'),
        layout_source: z.string().optional().describe('Count on this sheet instead of model space.'),
        position: point.optional().describe('Top left corner, needed for to "drawing".'),
        layout: z.string().optional().describe('Insert on this sheet (mm); default model space.'),
        text_height: z.number().positive().optional(),
        layer: entityProps.layer,
      }),

    cadTool(b, 'number_blocks',
      'Number symbols: writes prefix + running number into one attribute of every matching block, row by row (top to bottom, left to right) or by columns. ' +
        'only_empty keeps existing numbers and continues after the highest. Renumbering existing marks: ask first.',
      {
        blocks: z.array(z.string()).optional().describe('Block names, * allowed.'),
        handles: handles.optional(),
        tag: z.string().min(1),
        prefix: z.string().optional(),
        start: z.number().int().min(0).optional(),
        digits: z.number().int().min(1).max(6).optional(),
        order: z.enum(['rows', 'columns']).optional(),
        tolerance: z.number().positive().optional().describe('Max offset within one row / column, drawing units.'),
        only_empty: z.boolean().optional(),
        layout: z.string().optional(),
      }),

    cadTool(b, 'export_excel',
      'Write the last shop_table, or tables of the drawing (handles), to an .xlsx in the project folder "Shop ClaudeCAD" (no project: next to the drawing). Only when the user ' +
        'asks for Excel (refused otherwise: request_confirmation, tool = "export_excel"); an existing file needs their yes to overwrite. Tell the user the full path.',
      { name: z.string().optional().describe('File name without folder.'), tables: handles.optional() }),
  ];
}
