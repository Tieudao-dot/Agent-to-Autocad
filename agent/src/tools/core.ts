/**
 * Tools always sent to Claude with every request (docs/ke-hoach-giam-token-tool.md, P3). Every other ClaudeCAD tool
 * is deferred: Claude sees only its name and loads its schema with ToolSearch the first time it needs it in a chat
 * (it then stays loaded; the prompt cache is kept because loaded tools are sent with defer_loading).
 *
 * Keep here what most drawing turns use, what the self-check hook / plan / confirmation flows call by themselves,
 * and the reading tools Claude calls before anything else.
 */
export const ALWAYS_LOADED: ReadonlySet<string> = new Set([
  // reading the drawing (every task starts here)
  'get_drawing_info', 'list_layers', 'list_entities', 'get_entity', 'get_bounding_box', 'measure_distance',
  // self-check and exact points (the Stop hook asks for verify_drawing)
  'verify_drawing', 'set_chat_standard', 'get_snap_points', 'batch_execute',
  // the usual drawing
  'draw_line', 'draw_polyline', 'draw_rectangle', 'draw_circle', 'draw_arc', 'add_text', 'add_dim_linear', 'create_layer',
  // the usual changes
  'move_entities', 'copy_entities', 'erase_entities', 'offset_entity', 'trim_entities', 'set_entity_props',
  // looking and undoing
  'capture_view', 'undo_last_turn',
  // palette cards (interaction.ts)
  'request_confirmation', 'ask_user', 'propose_plan', 'report_progress', 'suggest_next_steps', 'propose_skill', 'record_decision',
]);

/** The SDK's tool-search tool, enabled for the session (session.ts). */
export const TOOL_SEARCH = 'ToolSearch';
