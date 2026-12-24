import { z } from 'zod';
import { cadTool, handles, type AnyTool, type ToolBridge } from './common.js';

/** Codes verify_drawing reports (docs/ke-hoach-tu-kiem.md); kept in sync with VerifyRules.Codes (C#). */
export const VERIFY_CODES = [
  'GAP',
  'OVERSHOOT',
  'OPEN_POLY',
  'ZERO_LEN',
  'DUPLICATE',
  'ARC_MISMATCH',
  'LAYER_0',
  'TEXT_OVERLAP',
  'STRAY',
  'COUNT',
  'LAYER_UNKNOWN',
  'PROP_OVERRIDE',
  'TEXT_HEIGHT',
  'DIM_STYLE',
  'OVERLAP',
  'NONZERO_Z',
  'OUT_OF_BASE',
] as const;

export const VERIFY_TOOL = 'verify_drawing';
export const CHAT_STANDARD_TOOL = 'set_chat_standard';

/** Self-check before a turn reports done: measured by the plugin, not by looking at a picture. */
export function verifyTools(b: ToolBridge): AnyTool[] {
  return [
    cadTool(b, VERIFY_TOOL,
      'Self-check what THIS TURN drew or changed, measured on the real drawing (not a picture). Call it after drawing / modifying and BEFORE you report ' +
        'that the task is done; the turn cannot end with unchecked or unfixed changes. Default: checks every object this turn created or changed, ' +
        'against its neighbours. Codes: GAP (two ends closer than gap_mm but not touching), OVERSHOOT (a line runs a few mm past an intersection), ' +
        'OPEN_POLY (polyline whose ends meet but is not closed), ZERO_LEN, DUPLICATE (identical object on the same layer), ARC_MISMATCH (an arc end ' +
        'touches nothing, e.g. a door swing not reaching the jamb), LAYER_0 (objects on layer 0 / Defpoints), TEXT_OVERLAP (texts / dimension texts ' +
        'overlapping), STRAY (an object far from the rest of what this turn drew), COUNT (new objects per layer differ from "expect"); with a ' +
        'skill that has a layer table / text table: LAYER_UNKNOWN (layer not in the standard, unless the user asked for it by name), ' +
        'PROP_OVERRIDE (color / linetype / lineweight set on the object instead of ByLayer), TEXT_HEIGHT (height not in the skill\'s table × ' +
        'print scale), DIM_STYLE (dimension scale / text height not the skill\'s); OVERLAP (collinear lines overlapping in part), NONZERO_Z ' +
        '(objects off Z = 0); with an attached base drawing: OUT_OF_BASE (a new object entirely outside the base). ' +
        'auto_fix (default true) repairs the safe ones on this turn\'s objects only, in the same undo step: joins GAPs, closes OPEN_POLYs, erases ' +
        'DUPLICATE / ZERO_LEN copies. Every other issue must be fixed with the normal tools, then call it again. ' +
        'Returns {checked, ok, issues: [{code, objects, message, fix, at}], fixed?, more?}.',
      {
        handles: handles
          .max(5000)
          .optional()
          .describe('Check these objects instead of the ones this turn created / changed (e.g. when the user asks to check existing objects; they are never auto-fixed).'),
        expect: z
          .record(z.string(), z.number().int().min(0))
          .optional()
          .describe('Planned number of NEW objects per layer, written down before drawing, e.g. {"A-WALL": 4, "A-DOOR": 2, "A-DIM": 7}. Enables COUNT.'),
        gap: z
          .number()
          .min(0.1)
          .max(1000)
          .optional()
          .describe('Largest gap / overshoot / open-polyline distance treated as a mistake, in mm. Only when the user gave one; default: the skill\'s "Ngưỡng khe hở", else 10. Wider gaps are intentional (openings).'),
        auto_fix: z.boolean().optional().describe('Repair the safe issues automatically (default true). Read-only drawings are never changed.'),
      }),
    cadTool(b, CHAT_STANDARD_TOOL,
      'Save values the user confirmed in this chat (parameter answer, project notes) that differ from the skill\'s tables; drawing tools and ' +
        'verify_drawing use them instead for the rest of the chat. Call once before drawing. Only values the user stated: a layer ' +
        'the user has not named in this chat is refused, so leave out layers you chose yourself. Does not change the drawing.',
      {
        texts: z
          .array(z.object({ label: z.string().describe('Row label, e.g. "Tên phòng"'), paper_mm: z.number().positive() }))
          .optional()
          .describe('Text heights on paper'),
        dim_text_mm: z.number().positive().optional(),
        layers: z
          .array(z.object({ name: z.string(), color: z.number().int().min(1).max(255).optional(), linetype: z.string().optional(), lineweight: z.number().optional() }))
          .optional(),
        gap_mm: z.number().optional(),
        scale: z.string().optional().describe('"1:50"; only used while the palette\'s scale box is empty'),
        reset: z.boolean().optional().describe('Forget earlier values first'),
      },
      { readOnly: true }),
  ];
}
