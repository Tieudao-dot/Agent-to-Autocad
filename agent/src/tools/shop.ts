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

    cadTool(b, 'finish_comments',
      'After consultant comments are fixed in the drawing: revision, title block, tables, revision cloud and the comment list in one go. plan writes nothing and returns the steps; ' +
        'then request_confirmation with tool = "finish_comments"; after the yes, run (no other arguments). A revision not yet submitted is reused.',
      {
        action: z.enum(['plan', 'run']).optional(),
        items: z.array(z.number().int().positive()).min(1).max(100).optional().describe('plan: comment numbers.'),
        text: z.string().optional().describe('plan: what was fixed.'),
        handles: handles.max(500).optional().describe('plan: objects changed, for the clouds.'),
        date: z.string().optional().describe('dd/mm/yyyy, default today.'),
        no: z.string().optional().describe('Revision mark; default the next one.'),
        revise: z.boolean().optional(),
        cloud: z.boolean().optional(),
        layer: z.string().optional().describe('Cloud layer.'),
      }),

    cadTool(b, 'go_to_comment',
      'Open the sheet of a consultant comment and zoom to its place. Returns the box on paper and, through the viewport, in model space (model_box): look there with find_entities or capture_view.',
      { no: z.number().int().positive() },
      { readOnly: true }),

    cadTool(b, 'shop_table',
      'Tables computed by the plugin, never by you: kind "sheets" = drawing index (project list + the open file), "quantities" = count / length (m) / area (m²) ' +
        'of what is really in the drawing. to "answer" (default) only returns it, "drawing" inserts a table at position; refresh: true recomputes every table inserted before ' +
        '(keeps place and column widths). No groups = count every block name. Report the notes (hidden objects, xrefs not counted, hatch + outline). ' +
        'Excel: export_excel afterwards.',
      {
        kind: z.enum(['sheets', 'quantities', 'revisions', 'submittals', 'project_quantities']).optional()
          .describe('revisions = of the sheet on layout_source; project_quantities = last folder_quantities.'),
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

    cadTool(b, 'dim_chain',
      'Dimension string along grid axes and walls: finds the measuring points itself from handles, or layers + window. Without through: objects perpendicular to the direction ' +
        '(axes, wall faces). With through: every place the objects cross a line through that point. Adds an overall dimension. The dimensions follow the objects when tools move them; ' +
        'refresh: true after manual edits. Text size follows the print scale.',
      {
        refresh: z.boolean().optional(),
        handles: z.array(z.string()).optional().describe('Handles, or "BASE|handle".'),
        layers: z.array(z.string()).optional().describe('* allowed.'),
        window: z.array(z.number()).optional().describe('[x1, y1, x2, y2]'),
        direction: z.enum(['horizontal', 'vertical']).optional(),
        line_point: point.optional().describe('Where the dimension line runs. Needed unless refresh.'),
        through: point.optional(),
        range: z.array(z.number()).optional().describe('[from, to] along the direction.'),
        overall: z.boolean().optional(),
        spacing: z.number().positive().optional(),
        scale: z.number().positive().optional().describe('Denominator of the viewport that shows it.'),
        dim_style: z.string().optional(),
        layer: entityProps.layer,
        layout: z.string().optional(),
      }),

    cadTool(b, 'sheet_ref',
      'Section and detail marks that point to a sheet. insert: mark with label + number of an existing sheet (section: p1, p2, look = viewing side seen from p1 to p2). ' +
        'link: make an existing block follow a sheet. The number then follows the sheet when it is renumbered. check / refresh: marks whose number no longer matches.',
      {
        action: z.enum(['insert', 'link', 'refresh', 'check']).optional(),
        kind: z.enum(['detail', 'section']).optional(),
        label: z.string().optional().describe('e.g. "A" or "3".'),
        sheet: z.string().optional().describe('Sheet number from folder_sheets.'),
        position: point.optional(),
        p1: point.optional(),
        p2: point.optional(),
        look: z.enum(['left', 'right']).optional(),
        block: z.string().optional().describe('Symbol block of the project; default a plain circle. Needs label_tag and sheet_tag.'),
        label_tag: z.string().optional(),
        sheet_tag: z.string().optional(),
        handle: handle.optional().describe('link: the block.'),
        scale: z.number().positive().optional(),
        layer: entityProps.layer,
        layout: z.string().optional(),
      }),

    cadTool(b, 'find_crossings',
      'List where lines of layer group a cross lines of layer group b in plan, also inside blocks and xrefs, with position and the elevation notes written nearby. ' +
        'Not a 3D clash check. merge = join crossings closer than this (ducts drawn with two lines).',
      {
        a: z.object({ layers: z.array(z.string()).min(1), xref: z.string().optional() }).describe('* allowed; xref = only inside this base.'),
        b: z.object({ layers: z.array(z.string()).min(1), xref: z.string().optional() }),
        window: z.array(z.number()).optional().describe('[x1, y1, x2, y2]'),
        merge: z.number().positive().optional(),
        level_radius: z.number().positive().optional().describe('Search radius for elevation notes, drawing units. Default 1500 mm.'),
        layout: z.string().optional(),
        limit: z.number().int().min(1).max(500).optional(),
      },
      { readOnly: true }),

    cadTool(b, 'convert_fonts',
      'Convert legacy Vietnamese fonts (TCVN3 .Vn*, VNI) in the drawing to Unicode text and fonts. preview counts and shows samples; apply only after the user agreed ' +
        '(request_confirmation, tool = "convert_fonts"). One U reverts it. Only when the user asks; reading never needs it.',
      {
        action: z.enum(['preview', 'apply']).optional(),
        font: z.string().optional().describe('Default Times New Roman / Arial by the old font.'),
        skip_blocked: z.boolean().optional(),
      }),

    cadTool(b, 'export_excel',
      'Write the last shop_table, or tables of the drawing (handles), to an .xlsx in the project folder "Shop ClaudeCAD" (no project: next to the drawing). Only when the user ' +
        'asks for Excel (refused otherwise: request_confirmation, tool = "export_excel"); an existing file needs their yes to overwrite. Tell the user the full path.',
      { name: z.string().optional().describe('File name without folder.'), tables: handles.optional() }),
  ];
}
