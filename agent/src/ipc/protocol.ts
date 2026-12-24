/**
 * ClaudeCAD IPC protocol (spec §6): JSON Lines over a named pipe, UTF-8 without BOM.
 * One JSON object per line, in both directions.
 */
import { StringDecoder } from 'node:string_decoder';

export const ERROR_CODES = [
  'INVALID_PARAMS',
  'ENTITY_NOT_FOUND',
  'LAYER_NOT_FOUND',
  'BLOCK_NOT_FOUND',
  'LOCKED',
  'ACAD_ERROR',
  'TIMEOUT',
  'TOO_MANY_ENTITIES',
  'READ_ONLY', // the user turned on "Chỉ xem" for this drawing
  'UNKNOWN_TOOL',
] as const;
export type ErrorCode = (typeof ERROR_CODES)[number] | (string & {});

// ---------------------------------------------------------------- sidecar -> plugin

export interface ToolCallMessage {
  id: string;
  type: 'tool_call';
  tool: string;
  params: Record<string, unknown>;
}

export interface AgentTextMessage {
  type: 'agent_text';
  delta: string;
}

/** Closes the current text block so the palette starts a new bubble for the next text. */
export interface AgentTextEndMessage {
  type: 'agent_text_end';
}

export interface ToolStatusMessage {
  type: 'tool_status';
  tool: string;
  state: 'running' | 'done' | 'error';
  /** Duration of the call in ms (done/error). */
  ms?: number;
  /** Short Vietnamese result summary for the activity log, e.g. "12 đối tượng". */
  summary?: string;
  /** Error message (state = error). */
  error?: string;
  /** Handles created/changed by the call (for "Xem kết quả"). */
  handles?: string[];
}

export interface TurnUsage {
  input_tokens: number;
  output_tokens: number;
  /** Estimated cost of the whole session so far (USD). */
  session_cost_usd?: number;
}

export interface TurnEndMessage {
  type: 'turn_end';
  /** turn_id of the user_message this turn answers (lets the plugin ignore a late turn_end). */
  turn_id?: string;
  /** Set when the turn failed (not when it was cancelled by the user). */
  error?: string;
  cancelled?: boolean;
  usage?: TurnUsage;
  /**
   * Size of the conversation after this turn, in tokens: the last request's input (with the cache) + its output.
   * `usage` sums every request of the turn, so it is not the conversation size. The palette offers to compact
   * above CompactAdvice.Threshold.
   */
  context_tokens?: number;
}

/** End of a "Nén ngay" compaction (compact message). */
export interface CompactEndMessage {
  type: 'compact_end';
  ok: boolean;
  /** Conversation size before / after, in tokens (from the SDK's compact boundary). */
  pre_tokens?: number;
  post_tokens?: number;
  error?: string;
}

/** Claude asks the user to confirm a destructive operation (card with buttons). */
export interface ConfirmRequestMessage {
  type: 'confirm_request';
  id: string;
  text: string;
  count?: number;
  /** Entities to highlight with "Xem trước". */
  handles?: string[];
  /** The print / save tool this card is about (OutputGate): agreeing allows exactly that tool. */
  tool?: string;
}

/** Session id of the conversation, so the plugin can resume it per drawing. */
export interface SessionInfoMessage {
  type: 'session_info';
  session_id: string;
  model: string;
}

export interface RateLimitMessage {
  type: 'rate_limit';
  status: string;
  utilization?: number;
  resets_at?: number;
  limit_type?: string;
}

/** Skills that the next message will use, after reload_skills. */
export interface SkillsReloadedMessage {
  type: 'skills_reloaded';
  skills: string[];
}

/** Current model / effort after set_options. */
export interface OptionsMessage {
  type: 'options';
  model?: string;
  effort?: string;
}

/** Next-step buttons under the reply (suggest_next_steps tool, or the SDK's predicted next prompt). */
export interface SuggestionsMessage {
  type: 'suggestions';
  items: string[];
  source: 'tool' | 'sdk';
}

/** Plan card ("Làm" / "Sửa kế hoạch" / "Bỏ") before a big task. */
export interface PlanRequestMessage {
  type: 'plan_request';
  id: string;
  summary: string;
  steps: string[];
}

/** ask_user: questions Claude needs answered before it can go on (popup, one at a time). */
export interface AskRequestMessage {
  type: 'ask_request';
  id: string;
  questions: Array<{ question: string; why?: string; options?: Array<{ label: string; detail?: string }>; handles?: string[] }>;
  /** Markdown explanation shown above the questions. */
  context?: string;
}

/**
 * "Tự động làm" (FB-24): something Claude decided without asking. Same key = replaces the earlier line (running totals).
 * basis: what the decision rests on; "auto" = a confirmation that is skipped in this mode.
 */
export interface AutoDecisionMessage {
  type: 'auto_decision';
  key: string;
  problem: string;
  choice: string;
  basis: 'rule' | 'base' | 'request' | 'skill' | 'assumption' | 'auto';
  source?: string;
  handles?: string[];
}

/**
 * Step progress of a multi-step task (report_progress tool): the step Claude is starting, 1-based. steps is sent
 * only when the task had no plan card; otherwise the palette uses the steps of the plan the user approved.
 * Not a drawing operation: it is not counted by the confirmation gate and does not show as a tool call.
 */
export interface ProgressMessage {
  type: 'progress';
  step: number;
  steps?: string[];
  note?: string;
}

/** A SKILL.md drafted by Claude from the conversation, for the user to review and add. */
export interface SkillDraftMessage {
  type: 'skill_draft';
  name: string;
  description: string;
  content: string;
}

/** Extension: non-fatal error to show in the palette. */
export interface AgentErrorMessage {
  type: 'agent_error';
  message: string;
  /** SDK error kind when known, e.g. "authentication_failed" (the palette then offers "Đăng nhập Claude"). */
  code?: string;
}

/** Extension: sidecar is connected and the agent session is configured. */
export interface ReadyMessage {
  type: 'ready';
  info: string;
  version: string;
}

/** Extension: confirmation that new_session started a fresh conversation. */
export interface SessionResetMessage {
  type: 'session_reset';
}

/** Answer to an ask message. */
export interface AskResultMessage {
  type: 'ask_result';
  id: string;
  ok: boolean;
  /** meanings: other phrasings. */
  items?: string[];
  /** rules: proposed rule rows (validated by the plugin again). */
  rules?: unknown[];
  error?: string;
}

export type SidecarToPlugin =
  | AskResultMessage
  | ToolCallMessage
  | AgentTextMessage
  | AgentTextEndMessage
  | ToolStatusMessage
  | TurnEndMessage
  | AgentErrorMessage
  | ReadyMessage
  | SessionResetMessage
  | ConfirmRequestMessage
  | SessionInfoMessage
  | RateLimitMessage
  | OptionsMessage
  | SkillsReloadedMessage
  | AutoDecisionMessage
  | SuggestionsMessage
  | PlanRequestMessage
  | AskRequestMessage
  | ProgressMessage
  | SkillDraftMessage
  | CompactEndMessage;

// ---------------------------------------------------------------- plugin -> sidecar

export interface ImageAttachment {
  media_type: 'image/png' | 'image/jpeg' | 'image/gif' | 'image/webp';
  /** Base64 data without the data: prefix. */
  data: string;
}

/** A Word / Excel / PDF / text file attached to a message: short ones carry their text, long ones are read with attached_read. */
export interface FileAttachment {
  name: string;
  kind: string;
  kb?: number;
  mode: 'inline' | 'tool';
  pages?: number;
  sheets?: string[];
  notes?: string[];
  /** mode "inline": the whole text of the file. */
  text?: string;
}

export const MAX_FILE_ATTACHMENTS = 10;
const MAX_FILE_TEXT_CHARS = 60_000;

export interface UserAttachments {
  /** Objects the user selected in the drawing (layers = objects per layer of the selection). */
  selection?: { handles: string[]; count?: number; summary?: string; layers?: Record<string, number> };
  images?: ImageAttachment[];
  files?: FileAttachment[];
  /** Layers the user ticked in the palette's layer picker: the request is about them. */
  layers?: { names: string[]; counts?: Record<string, number>; total?: number };
}

function countMap(v: unknown): Record<string, number> | undefined {
  if (typeof v !== 'object' || v === null || Array.isArray(v)) return undefined;
  const out: Record<string, number> = {};
  for (const [k, n] of Object.entries(v as Record<string, unknown>).slice(0, 2000)) {
    if (k && typeof n === 'number' && n >= 0) out[k] = Math.floor(n);
  }
  return Object.keys(out).length ? out : undefined;
}

export interface UserContext {
  /** Drafting standard chosen in the palette (skill name) or undefined = automatic. */
  standard?: string;
  /** Print scale chosen in the palette, e.g. "1:100". */
  scale?: string;
  /** "Chỉ xem": the plugin refuses every write; Claude should only read and answer. */
  read_only?: boolean;
  /** Project / drawing notes the user wants applied to every request. */
  notes?: string;
  /** false = the user turned off visual self-checks (capture_view). */
  visual_check?: boolean;
  /** false = the user turned off plan cards before big tasks. */
  plan_first?: boolean;
  /** false = the user turned off next-step buttons. */
  suggestions?: boolean;
  /** v0.7: what the user changed by hand outside the chat since the last chat turn. */
  manual_changes?: ManualChanges;
  /** Another chat tab of the same drawing changed it since the last turn of this one (FB-17). */
  other_chat_changed?: boolean;
  /** Notes shared by all drawings and chats of the project; the user approved every line (docs/spec-lam-viec-song-song.md, đợt 7). */
  shared_notes?: string;
  /** Other chat tabs the user names in this message: send_to_tab may pass a message to exactly these. */
  tabs?: Array<{ number: number; name: string; file?: string }>;
  /** This message was passed on from another chat tab at the user's request (its name): information, never an approval. */
  from_tab?: string;
  /** The user is looking at another drawing: these tools wait until this one is back in front. */
  drawing_behind?: string[];
  /** "Tự động làm" (FB-24): true = decide without asking; false = it was on earlier in this chat and is off again. */
  auto_decide?: boolean;
  /** "Hỏi kỹ" in ⚙ (FB-26): only small points are decided without asking. */
  ask_level?: 'careful';
  /** Bộ quy tắc dự án đang bật (docs/ke-hoach-tim-kiem-bo-quy-tac.md): tên bộ + các quy tắc liên quan tới tin này. */
  rules?: { name: string; text: string; total?: number; conflicts?: string; others?: string };
  /** Project standard taken from the base drawing (layers, text sizes), approved by the user. */
  base_standard?: string;
  /** The user's choice on the card shown because the request contradicts a project rule / the base drawing (this message only). */
  deviation?: { choice: 'rule' | 'request'; items: string[] };
  /** The user chose to fix these rule violations: propose = say how first, apply = the proposed fix was approved. */
  rule_fix?: { phase: 'propose' | 'apply'; items: string[] };
}

export interface ManualChanges {
  /** Vietnamese summary by kind and layer, e.g. "sửa 3 (A-WALL 2, A-TEXT 1); xóa 1 (A-DOOR 1)". */
  text: string;
  /** "session" = since the previous turn in this AutoCAD session; "previous" = since the last chat, in an earlier session or on another computer. */
  since: 'session' | 'previous';
  modified?: string[];
  erased?: string[];
  added?: string[];
  /** Handles left out of the lists (very large edits). */
  more?: number;
}

const HANDLE_RX = /^[0-9A-Fa-f]{1,16}$/;

/** "Thư mục làm việc" of the chat: a name (and file count); anything else = no folder. */
function parseFolder(v: unknown): { name: string; files?: number } | undefined {
  if (typeof v !== 'object' || v === null) return undefined;
  const f = v as Record<string, unknown>;
  if (typeof f.name !== 'string' || !f.name.trim()) return undefined;
  return { name: f.name.trim().slice(0, 120), ...(typeof f.files === 'number' && f.files >= 0 ? { files: Math.floor(f.files) } : {}) };
}

function parseManualChanges(v: unknown): ManualChanges | undefined {
  if (typeof v !== 'object' || v === null) return undefined;
  const m = v as Record<string, unknown>;
  if (typeof m.text !== 'string' || !m.text.trim()) return undefined;
  const list = (x: unknown) => (Array.isArray(x) ? x.filter((h): h is string => typeof h === 'string' && HANDLE_RX.test(h)).slice(0, 1000) : []);
  const out: ManualChanges = { text: m.text.trim().slice(0, 2000), since: m.since === 'previous' ? 'previous' : 'session' };
  for (const k of ['modified', 'erased', 'added'] as const) {
    const l = list(m[k]);
    if (l.length) out[k] = l;
  }
  if (typeof m.more === 'number' && m.more > 0) out.more = Math.floor(m.more);
  return out;
}

export interface UserMessage {
  type: 'user_message';
  text: string;
  /** File name of the active drawing (informational). */
  drawing?: string;
  attachments?: UserAttachments;
  context?: UserContext;
  /** The user edited their previous request; that turn was undone first. */
  edited?: boolean;
  /** Sent by a confirmation card button. */
  confirm?: 'yes' | 'no';
  /** Sent by the "Làm" button of a plan card. */
  plan?: 'approved';
  /** Echoed in turn_end. */
  turn_id?: string;
  /**
   * Skills of this chat (folder names in the skills library): exactly these are loaded. Absent (older
   * plugin) = the skills enabled in skills.json.
   */
  skills?: string[];
  /** The chat has a work folder ("Thư mục làm việc", only while the feature is on): name and file count. Absent = no folder tools. */
  folder?: { name: string; files?: number };
  /** Set by the sidecar (not the plugin): skills the user took out of / put into this chat since the last message. */
  skills_removed?: string[];
  skills_added?: string[];
}

export interface SetOptionsMessage {
  type: 'set_options';
  model?: string;
  effort?: string;
}

/** The palette added / removed / toggled / edited a skill: load the skills again. */
export interface ReloadSkillsMessage {
  type: 'reload_skills';
}

/** "Nén ngay": compact the conversation now (never shown as a user message). */
export interface CompactMessage {
  type: 'compact';
}

/** Switch to the conversation of another drawing (resume its session if known). */
export interface SwitchSessionMessage {
  type: 'switch_session';
  session_id?: string;
  /** Drawing saved under another name: continue in a new session that starts as a copy of session_id. */
  fork?: boolean;
}

export interface CancelMessage {
  type: 'cancel';
}

/**
 * One-shot question to Claude outside the chat (never in the conversation): "meanings" = other phrasings of a search
 * keyword (lớp 3), "rules" = a rule table proposed from the clauses the user ticked. Answered with ask_result.
 */
export interface AskMessage {
  type: 'ask';
  id: string;
  kind: 'meanings' | 'rules' | 'objects' | 'title';
  text: string;
  excerpts?: Array<{ source: string; text: string }>;
}

export interface NewSessionMessage {
  type: 'new_session';
}

export interface ToolError {
  code: ErrorCode;
  message: string;
}

export interface ToolResponseOk {
  id: string;
  ok: true;
  result: unknown;
}

export interface ToolResponseErr {
  id: string;
  ok: false;
  error: ToolError;
}

export type ToolResponse = ToolResponseOk | ToolResponseErr;

/** Stop a pending ask (the plugin gave up: closed window, timeout): the one-shot Claude call is aborted. */
export interface AskCancelMessage {
  type: 'ask_cancel';
  id: string;
}

/** A tool call waits for the user to bring its drawing to the front (true), or goes on now (false). */
export interface ToolWaitMessage {
  type: 'tool_wait';
  id: string;
  waiting: boolean;
}

export type PluginToSidecar =
  | ToolWaitMessage
  | UserMessage
  | AskMessage
  | AskCancelMessage
  | CancelMessage
  | NewSessionMessage
  | SetOptionsMessage
  | SwitchSessionMessage
  | ReloadSkillsMessage
  | CompactMessage
  | ToolResponse;

const MEDIA_TYPES = new Set(['image/png', 'image/jpeg', 'image/gif', 'image/webp']);

function parseFiles(v: unknown): FileAttachment[] | undefined {
  if (!Array.isArray(v)) return undefined;
  const out: FileAttachment[] = [];
  let budget = MAX_FILE_TEXT_CHARS;
  for (const raw of v.slice(0, MAX_FILE_ATTACHMENTS)) {
    if (typeof raw !== 'object' || raw === null) continue;
    const f = raw as Record<string, unknown>;
    if (typeof f.name !== 'string' || !f.name.trim()) continue;
    const kind = typeof f.kind === 'string' ? f.kind.slice(0, 16) : 'text';
    // the plugin caps the text it embeds; the sidecar enforces it again (whatever does not fit is read with attached_read)
    let mode: 'inline' | 'tool' = f.mode === 'inline' && typeof f.text === 'string' ? 'inline' : 'tool';
    let text: string | undefined;
    if (mode === 'inline') {
      const t = f.text as string;
      if (t.length <= budget) { text = t; budget -= t.length; } else mode = 'tool';
    }
    const sheets = Array.isArray(f.sheets) ? f.sheets.filter((x): x is string => typeof x === 'string').slice(0, 50).map((x) => x.slice(0, 80)) : undefined;
    const notes = Array.isArray(f.notes) ? f.notes.filter((x): x is string => typeof x === 'string').slice(0, 10).map((x) => x.slice(0, 300)) : undefined;
    out.push({
      name: f.name.trim().slice(0, 200),
      kind,
      mode,
      ...(typeof f.kb === 'number' && f.kb >= 0 ? { kb: Math.floor(f.kb) } : {}),
      ...(typeof f.pages === 'number' && f.pages >= 0 ? { pages: Math.floor(f.pages) } : {}),
      ...(sheets && sheets.length ? { sheets } : {}),
      ...(notes && notes.length ? { notes } : {}),
      ...(text !== undefined ? { text } : {}),
    });
  }
  return out.length ? out : undefined;
}

function parseAttachments(v: unknown): UserAttachments | undefined {
  if (typeof v !== 'object' || v === null) return undefined;
  const a = v as Record<string, unknown>;
  const out: UserAttachments = {};
  const sel = a.selection as Record<string, unknown> | undefined;
  if (sel && Array.isArray(sel.handles)) {
    const layers = countMap(sel.layers);
    out.selection = {
      handles: sel.handles.filter((h): h is string => typeof h === 'string'),
      ...(typeof sel.count === 'number' ? { count: sel.count } : {}),
      ...(typeof sel.summary === 'string' ? { summary: sel.summary } : {}),
      ...(layers ? { layers } : {}),
    };
  }
  const lay = a.layers as Record<string, unknown> | undefined;
  if (lay && Array.isArray(lay.names)) {
    const names = lay.names.filter((n): n is string => typeof n === 'string' && n.length > 0 && n.length <= 255).slice(0, 500);
    if (names.length) {
      const counts = countMap(lay.counts);
      out.layers = {
        names,
        ...(counts ? { counts } : {}),
        ...(typeof lay.total === 'number' && lay.total >= 0 ? { total: Math.floor(lay.total) } : {}),
      };
    }
  }
  if (Array.isArray(a.images)) {
    const imgs = a.images.filter(
      (i): i is ImageAttachment =>
        typeof i === 'object' && i !== null && MEDIA_TYPES.has((i as any).media_type) && typeof (i as any).data === 'string',
    );
    if (imgs.length) out.images = imgs.map((i) => ({ media_type: i.media_type, data: i.data }));
  }
  const files = parseFiles(a.files);
  if (files) out.files = files;
  return out.selection || out.images || out.layers || out.files ? out : undefined;
}

function parseContext(v: unknown): UserContext | undefined {
  if (typeof v !== 'object' || v === null) return undefined;
  const c = v as Record<string, unknown>;
  const out: UserContext = {};
  if (typeof c.standard === 'string' && c.standard) out.standard = c.standard;
  if (typeof c.scale === 'string' && c.scale) out.scale = c.scale;
  if (c.read_only === true) out.read_only = true;
  if (typeof c.notes === 'string' && c.notes.trim()) out.notes = c.notes.trim().slice(0, 9000);
  if (c.visual_check === false) out.visual_check = false;
  if (c.plan_first === false) out.plan_first = false;
  if (c.suggestions === false) out.suggestions = false;
  const manual = parseManualChanges(c.manual_changes);
  if (manual) out.manual_changes = manual;
  if (c.other_chat_changed === true) out.other_chat_changed = true;
  if (typeof c.shared_notes === 'string' && c.shared_notes.trim()) out.shared_notes = c.shared_notes.trim().slice(0, 8000);
  if (Array.isArray(c.tabs)) {
    const tabs = (c.tabs as Array<Record<string, unknown> | null>)
      .filter((t): t is Record<string, unknown> => !!t && typeof t.number === 'number' && Number.isInteger(t.number) && t.number > 0)
      .map((t) => ({ number: t.number as number, name: typeof t.name === 'string' ? t.name.slice(0, 80) : '', ...(typeof t.file === 'string' && t.file ? { file: t.file.slice(0, 200) } : {}) }));
    if (tabs.length) out.tabs = tabs;
  }
  if (typeof c.from_tab === 'string' && c.from_tab.trim()) out.from_tab = c.from_tab.trim().slice(0, 100);
  if (Array.isArray(c.drawing_behind)) {
    const tools = c.drawing_behind.filter((t): t is string => typeof t === 'string' && /^[a-z_]{1,60}$/.test(t)).slice(0, 60);
    if (tools.length) out.drawing_behind = tools;
  }
  if (c.ask_level === 'careful') out.ask_level = 'careful';
  if (typeof c.auto_decide === 'boolean') out.auto_decide = c.auto_decide;
  const r = c.rules as Record<string, unknown> | undefined;
  if (r && typeof r === 'object' && typeof r.text === 'string' && r.text.trim()) {
    out.rules = {
      name: typeof r.name === 'string' && r.name.trim() ? r.name.trim().slice(0, 80) : 'Bộ quy tắc',
      text: r.text.trim().slice(0, 8000),
      ...(typeof r.total === 'number' && r.total > 0 ? { total: Math.floor(r.total) } : {}),
      ...(typeof r.conflicts === 'string' && r.conflicts.trim() ? { conflicts: r.conflicts.trim().slice(0, 3000) } : {}),
      ...(typeof r.others === 'string' && r.others.trim() ? { others: r.others.trim().slice(0, 1000) } : {}),
    };
  }
  if (typeof c.base_standard === 'string' && c.base_standard.trim()) out.base_standard = c.base_standard.trim().slice(0, 4000);
  const dev = c.deviation as Record<string, unknown> | undefined;
  if (dev && typeof dev === 'object' && (dev.choice === 'rule' || dev.choice === 'request') && Array.isArray(dev.items)) {
    const items = dev.items.filter((x): x is string => typeof x === 'string' && x.trim() !== '').slice(0, 6).map((x) => x.trim().slice(0, 400));
    if (items.length > 0) out.deviation = { choice: dev.choice, items };
  }
  const fix = c.rule_fix as Record<string, unknown> | undefined;
  if (fix && typeof fix === 'object' && (fix.phase === 'propose' || fix.phase === 'apply') && Array.isArray(fix.items)) {
    const items = fix.items.filter((x): x is string => typeof x === 'string' && x.trim() !== '').slice(0, 60).map((x) => x.trim().slice(0, 500));
    if (items.length > 0) out.rule_fix = { phase: fix.phase, items };
  }
  return Object.keys(out).length > 0 ? out : undefined;
}

// ---------------------------------------------------------------- encode / decode

/** Serializes one message as a single JSON line (terminated by "\n"). */
export function encodeMessage(msg: unknown): string {
  const json = JSON.stringify(msg);
  if (json === undefined) throw new TypeError('message is not JSON-serializable');
  // JSON.stringify never emits raw newlines inside strings, so the line is safe.
  return json + '\n';
}

export class ProtocolError extends Error {}

/**
 * Validates and classifies a parsed JSON value coming from the plugin.
 * Throws ProtocolError for anything that is not a known message.
 */
export function parsePluginMessage(value: unknown): PluginToSidecar {
  if (typeof value !== 'object' || value === null || Array.isArray(value)) {
    throw new ProtocolError('message must be a JSON object');
  }
  const m = value as Record<string, unknown>;

  if (typeof m.id === 'string' && typeof m.ok === 'boolean') {
    if (m.ok) return { id: m.id, ok: true, result: m.result ?? null };
    const err = m.error as Record<string, unknown> | undefined;
    if (!err || typeof err.code !== 'string' || typeof err.message !== 'string') {
      throw new ProtocolError(`response ${m.id}: error must be {code, message}`);
    }
    return { id: m.id, ok: false, error: { code: err.code, message: err.message } };
  }

  switch (m.type) {
    case 'user_message': {
      if (typeof m.text !== 'string') throw new ProtocolError('user_message.text must be a string');
      const attachments = parseAttachments(m.attachments);
      const context = parseContext(m.context);
      return {
        type: 'user_message',
        text: m.text,
        ...(typeof m.drawing === 'string' ? { drawing: m.drawing } : {}),
        ...(attachments ? { attachments } : {}),
        ...(context ? { context } : {}),
        ...(m.edited === true ? { edited: true } : {}),
        ...(m.confirm === 'yes' || m.confirm === 'no' ? { confirm: m.confirm } : {}),
        ...(m.plan === 'approved' ? { plan: 'approved' as const } : {}),
        ...(typeof m.turn_id === 'string' && m.turn_id ? { turn_id: m.turn_id.slice(0, 64) } : {}),
        ...(Array.isArray(m.skills)
          ? { skills: [...new Set(m.skills.filter((x: unknown): x is string => typeof x === 'string' && /^[a-z0-9][a-z0-9-]{0,63}$/.test(x)))] }
          : {}),
        ...(parseFolder(m.folder) ? { folder: parseFolder(m.folder) } : {}),
      };
    }
    case 'set_options':
      return {
        type: 'set_options',
        ...(typeof m.model === 'string' && m.model ? { model: m.model } : {}),
        ...(typeof m.effort === 'string' && m.effort ? { effort: m.effort } : {}),
      };
    case 'reload_skills':
      return { type: 'reload_skills' };
    case 'switch_session':
      return { type: 'switch_session', ...(typeof m.session_id === 'string' && m.session_id ? { session_id: m.session_id, ...(m.fork === true ? { fork: true } : {}) } : {}) };
    case 'cancel':
      return { type: 'cancel' };
    case 'new_session':
      return { type: 'new_session' };
    case 'compact':
      return { type: 'compact' };
    case 'tool_wait':
      if (typeof m.id !== 'string' || typeof m.waiting !== 'boolean') throw new ProtocolError('tool_wait needs id and waiting');
      return { type: 'tool_wait', id: m.id, waiting: m.waiting };
    case 'ask_cancel':
      if (typeof m.id !== 'string' || !m.id || m.id.length > 64) throw new ProtocolError('ask_cancel.id must be a short string');
      return { type: 'ask_cancel', id: m.id };
    case 'ask': {
      if (typeof m.id !== 'string' || !m.id || m.id.length > 64) throw new ProtocolError('ask.id must be a short string');
      if (m.kind !== 'meanings' && m.kind !== 'rules' && m.kind !== 'objects' && m.kind !== 'title') throw new ProtocolError('ask.kind must be meanings | rules | objects | title');
      if (typeof m.text !== 'string') throw new ProtocolError('ask.text must be a string');
      const ex = Array.isArray(m.excerpts)
        ? m.excerpts
            .filter((e: unknown): e is Record<string, unknown> => typeof e === 'object' && e !== null)
            .filter((e) => typeof e.text === 'string' && e.text.trim())
            .slice(0, 20)
            .map((e) => ({ source: typeof e.source === 'string' ? e.source.slice(0, 300) : '', text: (e.text as string).slice(0, 6000) }))
        : undefined;
      return { type: 'ask', id: m.id, kind: m.kind, text: m.text.slice(0, m.kind === 'objects' ? 80_000 : 500), ...(ex && ex.length ? { excerpts: ex } : {}) };
    }
    default:
      throw new ProtocolError(`unknown message type: ${JSON.stringify(m.type)}`);
  }
}

/**
 * Splits an incoming byte stream into JSON lines. Handles chunks that end in the
 * middle of a line or in the middle of a multi-byte UTF-8 character, CRLF line
 * endings and a leading BOM.
 */
export class LineDecoder {
  private readonly decoder = new StringDecoder('utf8');
  /** Pieces of the current (unfinished) line: a big message is joined once, not re-scanned at every chunk. */
  private parts: string[] = [];
  private partsLength = 0;
  private first = true;
  /** After an over-long line: drop everything up to its end, then read normally again. */
  private skipping = false;

  // 64 Mi characters: a message with 10 photos, 45 MB of data in all (= 60 M base64 characters), still fits
  constructor(private readonly maxLineLength = 64 * 1024 * 1024) {}

  /** Feeds a chunk; returns the complete lines it finished (without terminators). */
  push(chunk: Buffer | string): string[] {
    let text = typeof chunk === 'string' ? chunk : this.decoder.write(chunk);
    if (this.first && text.length > 0) {
      if (text.charCodeAt(0) === 0xfeff) text = text.slice(1);
      this.first = false;
    }
    const lines: string[] = [];
    let start = 0;
    let nl: number;
    while ((nl = text.indexOf('\n', start)) >= 0) {
      const piece = text.slice(start, nl);
      start = nl + 1;
      if (this.skipping) {
        this.skipping = false; // the end of the over-long line
        continue;
      }
      let line = this.parts.length ? this.parts.join('') + piece : piece;
      this.parts = [];
      this.partsLength = 0;
      if (line.endsWith('\r')) line = line.slice(0, -1);
      if (line.trim().length > 0) lines.push(line);
    }
    const rest = text.slice(start);
    if (rest.length > 0 && !this.skipping) {
      this.parts.push(rest);
      this.partsLength += rest.length;
      if (this.partsLength > this.maxLineLength) {
        this.parts = [];
        this.partsLength = 0;
        this.skipping = true; // the rest of this line must not be read as a new message
        throw new ProtocolError(`line longer than ${this.maxLineLength} characters`);
      }
    }
    return lines;
  }

  /** Remaining partial line at end of stream (normally empty). */
  flush(): string[] {
    const rest = this.parts.join('') + this.decoder.end();
    this.parts = [];
    this.partsLength = 0;
    return rest.trim().length > 0 ? [rest] : [];
  }
}

/** Default per-request timeout (spec §6: 30 s). */
export const DEFAULT_TOOL_TIMEOUT_MS = 30_000;
