/**
 * Numbers of one turn for measuring thinking tokens on real machines (docs/ke-hoach-giam-token-dot-4.md §11,
 * việc B). The API's output_tokens counts thinking and what Claude wrote together; the log line written here keeps
 * the size of what Claude wrote (characters of its text and of its tool calls' input), the number of requests and
 * how the turn started, so `npm run read-usage` can estimate thinking = output − visible. Only numbers and the
 * model / effort names are logged: never the chat's text, tool inputs or results.
 */

export interface TurnStats {
  /** new chat = first turn of a conversation; resume = a saved conversation continued by a new Claude process. */
  start: 'new chat' | 'resume' | 'same process';
  /** Seconds since the previous turn ended (undefined for the first turn since the assistant started). */
  gapS?: number;
  /** API requests of the turn (distinct assistant message ids). */
  requestIds: Set<string>;
  /** Usage of the turn's first request: what the prompt cache gave at the start of the turn. */
  first?: { input: number; cacheRead: number; cacheWrite: number };
  /** Model the API answered with (last request). */
  servedModel?: string;
  textChars: number;
  toolInputChars: number;
  thinkingBlocks: number;
  /** Characters of the thinking text the API returned (summarised or empty: not the billed size). */
  thinkingChars: number;
  /** Blocks already counted (the SDK sends each block once; this guards against repeats). */
  seen: Set<string>;
}

export function newTurnStats(): TurnStats {
  return { start: 'same process', requestIds: new Set(), textChars: 0, toolInputChars: 0, thinkingBlocks: 0, thinkingChars: 0, seen: new Set() };
}

/** The part of an SDK assistant message read here. */
export interface AssistantPayload {
  id?: string;
  model?: string;
  usage?: Record<string, number | undefined>;
  content?: Array<{ type?: string; text?: string; thinking?: string; input?: unknown }>;
}

/** Adds one main-thread assistant message (one or more content blocks of one API response). */
export function noteAssistant(st: TurnStats, m: AssistantPayload | undefined): void {
  if (!m) return;
  const id = typeof m.id === 'string' ? m.id : `#${st.requestIds.size}`;
  if (!st.requestIds.has(id)) {
    st.requestIds.add(id);
    const u = m.usage;
    if (!st.first && u) st.first = { input: u.input_tokens ?? 0, cacheRead: u.cache_read_input_tokens ?? 0, cacheWrite: u.cache_creation_input_tokens ?? 0 };
  }
  if (typeof m.model === 'string' && m.model) st.servedModel = m.model;
  for (const b of m.content ?? []) {
    let size = 0;
    if (b.type === 'text') size = (b.text ?? '').length;
    else if (b.type === 'tool_use') size = JSON.stringify(b.input ?? {}).length;
    else if (b.type === 'thinking' || b.type === 'redacted_thinking') size = (b.thinking ?? '').length;
    else continue;
    const key = `${id}|${b.type}|${size}`;
    if (st.seen.has(key)) continue;
    st.seen.add(key);
    if (b.type === 'text') st.textChars += size;
    else if (b.type === 'tool_use') st.toolInputChars += size;
    else {
      st.thinkingBlocks++;
      st.thinkingChars += size;
    }
  }
}

/** The log line ("turn: …"), written right after the "usage: …" line of the same turn. */
export function turnStatsLine(st: TurnStats, initModel: string, effort: string | undefined, sdkTurns?: number): string {
  const f = st.first;
  return (
    `turn: start ${st.start}, gap ${st.gapS === undefined ? '-' : `${st.gapS} s`}, ` +
    `model ${initModel || '-'} (served ${st.servedModel ?? '-'}), effort ${effort ?? 'default'}, ` +
    `requests ${st.requestIds.size}${typeof sdkTurns === 'number' ? ` (sdk turns ${sdkTurns})` : ''}, ` +
    `first request: input ${f?.input ?? 0}, cache read ${f?.cacheRead ?? 0}, cache write ${f?.cacheWrite ?? 0}, ` +
    `written: text ${st.textChars} chars, tool input ${st.toolInputChars} chars, thinking ${st.thinkingBlocks} blocks ${st.thinkingChars} chars`
  );
}

// ------------------------------------------------------------------ reading the log back (npm run read-usage)

export interface UsageRow {
  time: string;
  input: number;
  cacheRead: number;
  cacheWrite: number;
  output: number;
  toolSearches: number;
  start?: string;
  gapS?: number;
  model?: string;
  served?: string;
  effort?: string;
  requests?: number;
  firstCacheRead?: number;
  firstCacheWrite?: number;
  textChars?: number;
  toolInputChars?: number;
}

/**
 * Characters per token of what Claude writes, measured with @anthropic-ai/tokenizer (an older tokenizer: current
 * models use up to ~1.35× more tokens for the same text): Vietnamese chat text ~1.5, JSON tool input ~2.6.
 */
export const CHARS_PER_TOKEN = { text: 1.5, toolInput: 2.6 } as const;
/** Upper bound of the newer tokenizer's extra tokens (the visible part can be this much larger). */
export const NEWER_TOKENIZER = 1.35;

const num = (s: string | undefined) => (s === undefined ? undefined : Number(s));

/** Rows of a sidecar log: each "usage:" line, with the "turn:" line that follows it when there is one. */
export function parseUsageLog(text: string): UsageRow[] {
  const rows: UsageRow[] = [];
  for (const line of text.split(/\r?\n/)) {
    const u = /^(\S+) usage: input (\d+), cache read (\d+), cache write (\d+), output (\d+), tool searches (\d+)/.exec(line);
    if (u) {
      rows.push({ time: u[1]!, input: +u[2]!, cacheRead: +u[3]!, cacheWrite: +u[4]!, output: +u[5]!, toolSearches: +u[6]! });
      continue;
    }
    const t = /^\S+ turn: start ([a-z ]+), gap (-|\d+ s), model (\S+) \(served (\S+)\), effort (\S+), requests (\d+)(?: \(sdk turns \d+\))?, first request: input \d+, cache read (\d+), cache write (\d+), written: text (\d+) chars, tool input (\d+) chars/.exec(line);
    const last = rows[rows.length - 1];
    if (t && last && last.start === undefined) {
      Object.assign(last, {
        start: t[1], gapS: t[2] === '-' ? undefined : num(t[2]!.replace(' s', '')), model: t[3], served: t[4], effort: t[5],
        requests: +t[6]!, firstCacheRead: +t[7]!, firstCacheWrite: +t[8]!, textChars: +t[9]!, toolInputChars: +t[10]!,
      });
    }
  }
  return rows;
}

/** Visible output (tokens) estimated from the characters; undefined for an older log without the "turn:" line. */
export function visibleTokens(r: UsageRow): number | undefined {
  if (r.textChars === undefined || r.toolInputChars === undefined) return undefined;
  return Math.round(r.textChars / CHARS_PER_TOKEN.text + r.toolInputChars / CHARS_PER_TOKEN.toolInput);
}

/** Table of the turns and a short summary, as printed by `npm run read-usage`. */
export function usageReport(rows: UsageRow[]): string {
  const out: string[] = [];
  out.push(['time', 'start', 'gap s', 'model', 'effort', 'req', 'input', 'cache read', 'cache write', 'output', 'visible ~', 'thinking ~', 'thinking %', 'read %', '1st req write'].join('\t'));
  let totOut = 0;
  let totThink = 0;
  let totThinkMin = 0;
  let totIn = 0;
  let totRead = 0;
  for (const r of rows) {
    const vis = visibleTokens(r);
    const think = vis === undefined ? undefined : Math.max(0, r.output - vis);
    const inAll = r.input + r.cacheRead + r.cacheWrite;
    totOut += r.output;
    totIn += inAll;
    totRead += r.cacheRead;
    if (think !== undefined) {
      totThink += think;
      totThinkMin += Math.max(0, r.output - Math.round(vis! * NEWER_TOKENIZER));
    }
    out.push([
      r.time.replace(/\.\d+Z$/, 'Z'), r.start ?? '?', r.gapS ?? '-', r.model ?? '?', r.effort ?? '?', r.requests ?? '?',
      r.input, r.cacheRead, r.cacheWrite, r.output, vis ?? '?', think ?? '?',
      think === undefined || r.output === 0 ? '?' : `${Math.round((think / r.output) * 100)}%`,
      inAll ? `${Math.round((r.cacheRead / inAll) * 100)}%` : '-',
      r.firstCacheWrite ?? '?',
    ].join('\t'));
  }
  out.push('');
  out.push(`turns ${rows.length}; output ${totOut}; thinking ~${totThink} (at least ~${totThinkMin} if the newer tokenizer counts the visible part ×${NEWER_TOKENIZER}); cache read ${totIn ? Math.round((totRead / totIn) * 100) : 0}% of all input`);
  const firsts = rows.filter((r) => r.start === 'new chat' || r.start === 'resume');
  for (const r of firsts) {
    const hint =
      r.start === 'resume' && (r.firstCacheRead ?? 0) === 0 ? ' ← nothing read from the cache at the start (cache expired or the start of the request differs)' :
      r.start === 'new chat' && (r.firstCacheRead ?? 0) > 0 ? ' ← a new chat read the shared start from the cache' : '';
    out.push(`${r.start} at ${r.time}: gap ${r.gapS ?? '-'} s, first request cache read ${r.firstCacheRead ?? '?'}, cache write ${r.firstCacheWrite ?? '?'}${hint}`);
  }
  return out.join('\n');
}
