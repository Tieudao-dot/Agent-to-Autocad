/**
 * Việc D of docs/ke-hoach-giam-token-dot-4.md §13: the scenarios of measureTurns against the REAL API, with the
 * same fake plugin (drawing results of realistic size), to get real numbers for thinking and for the prompt cache
 * between drawings. Claude decides its own tool calls here; nothing is scripted but the user's messages.
 *
 *   cd agent && npm run build && npm run measure-real -- [outDir]
 *
 * Key: read from CLAUDECAD_MEASURE_API_KEY (its own name, so it never changes the Claude Code session this runs
 * in), handed to the assistant's Claude process as ANTHROPIC_API_KEY and never printed, logged or written: the log
 * lines kept are the assistant's own "usage:" / "turn:" lines (numbers only), scrubbed of the key all the same.
 *
 * Like the plugin, ONE AgentSession serves every chat: each scenario is a new chat of another drawing (a new
 * Claude process), right after the previous one, then the first chat is resumed — so the first request of each
 * chat shows whether the fixed start (tools + system prompt) came from the cache (§12).
 *
 * Options (environment):
 *   MEASURE_SET=cache          only the small cache check (3 short turns): run it first to estimate the cost
 *   MEASURE_ONLY=0,2           scenarios of measureTurns to run (default all)
 *   MEASURE_TURNS=4            at most this many turns per scenario (default 4)
 *   MEASURE_BUDGET_USD=5       stop before a turn that could go over (default 5)
 *   CLAUDECAD_MODEL / CLAUDECAD_EFFORT   the plugin's defaults when unset (model claude-opus-5-5, effort default)
 *   MEASURE_BASE_URL=http://127.0.0.1:…  dry run against a local fake API (checks the script, costs nothing)
 */
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { AgentSession } from '../agent/session.js';
import { type UsageRow, parseUsageLog, visibleTokens } from '../agent/turnStats.js';
import type { ToolResponse, UserMessage } from '../ipc/protocol.js';
import { type Drawing, SCENARIOS, fakeResult } from './measureTurns.js';

interface RealTurn {
  chat: string;
  label: string;
  message: Omit<UserMessage, 'type'>;
  drawing: Drawing;
  /** Go back to the chat of this label first (resume). */
  resume?: string;
}

export interface RealRow extends UsageRow {
  chat: string;
  label: string;
  costUsd?: number;
  error?: string;
  visible?: number;
  thinking?: number;
}

const SMALL: Drawing = { layers: ['0', 'A-WALL', 'A-DIM', 'A-TEXT'], entities: 40, blocks: 2 };

/** The small set: a new chat, a new chat of another drawing right after it, then back to the first (resume). */
function cacheSet(): RealTurn[] {
  return [
    { chat: 'X', label: 'X1 bản vẽ X, đoạn chat mới', drawing: SMALL, message: { text: 'vẽ một đường thẳng từ 0,0 tới 3000,0 trên layer A-WALL', drawing: 'do-cache-X.dwg', context: { scale: '1:100' } } },
    { chat: 'Y', label: 'Y1 bản vẽ Y, đoạn chat mới ngay sau X1', drawing: SMALL, message: { text: 'vẽ một đường tròn bán kính 500 tại 0,0 trên layer A-WALL', drawing: 'do-cache-Y.dwg', context: { scale: '1:100' } } },
    { chat: 'X', label: 'X2 quay lại bản vẽ X (resume)', drawing: SMALL, resume: 'X', message: { text: 'vẽ thêm một đường thẳng từ 0,0 tới 0,2000 trên layer A-WALL', drawing: 'do-cache-X.dwg', context: { scale: '1:100' } } },
  ];
}

/** The measureTurns scenarios, each a chat of its own drawing, then a resume of the first one. */
function scenarioSet(only: string[] | undefined, maxTurns: number): RealTurn[] {
  const out: RealTurn[] = [];
  SCENARIOS.forEach((sc, s) => {
    if (only && !only.includes(String(s))) return;
    const letter = sc.name.slice(0, 1);
    sc.turns.slice(0, maxTurns).forEach((t, i) => {
      out.push({ chat: letter, label: `${letter}${i + 1}`, drawing: sc.drawing, message: { ...t.message, drawing: `do-that-${letter}.dwg` } });
    });
  });
  const first = out[0];
  if (first && new Set(out.map((t) => t.chat)).size > 1) {
    out.push({ chat: first.chat, label: `${first.chat} resume`, drawing: first.drawing, resume: first.chat, message: { ...first.message, text: 'tóm tắt ngắn những gì đã làm trong bản vẽ này', confirm: undefined } });
  }
  return out;
}

/** Hides the key wherever it could appear (it never should). */
function scrub(s: string, key: string): string {
  return key ? s.split(key).join('[key]') : s;
}

export async function main(): Promise<void> {
  // read the key before anything else, then keep it out of the environment the CLI and its children see
  const key = process.env.CLAUDECAD_MEASURE_API_KEY ?? '';
  // the plugin's defaults unless set (read before the CLAUDE* variables are cleared below)
  const model = process.env.CLAUDECAD_MODEL || 'claude-opus-5-5';
  const fallbackModel = process.env.CLAUDECAD_FALLBACK_MODEL || 'claude-sonnet-5-5';
  const effort = process.env.CLAUDECAD_EFFORT || undefined;
  const baseUrl = process.env.MEASURE_BASE_URL;
  if (!key) {
    console.error('CLAUDECAD_MEASURE_API_KEY is not set: nothing was run.');
    process.exit(2);
  }
  for (const k of Object.keys(process.env)) if (/^(CLAUDE|CCR_|ANTHROPIC_|OTEL_)/i.test(k)) delete process.env[k];
  process.env.HOME = fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-home-'));
  process.env.ANTHROPIC_API_KEY = key;
  // a dry run of this script against a local fake API (never set for real measurements)
  if (baseUrl) {
    process.env.ANTHROPIC_BASE_URL = baseUrl;
    process.env.NO_PROXY = process.env.no_proxy = '127.0.0.1,localhost';
  }

  const outDir = process.argv[2] ?? fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-real-'));
  fs.mkdirSync(outDir, { recursive: true });
  const budget = Number(process.env.MEASURE_BUDGET_USD ?? '5');
  const turns = process.env.MEASURE_SET === 'cache'
    ? cacheSet()
    : scenarioSet(process.env.MEASURE_ONLY?.split(','), Number(process.env.MEASURE_TURNS ?? '4'));

  const here = path.dirname(fileURLToPath(import.meta.url));
  const logLines: string[] = [];
  let drawing: Drawing = SMALL;
  let done: (e: { error?: string; cost?: number }) => void = () => {};
  const sessionOf = new Map<string, string>();
  let lastSession: string | undefined;
  const session = new AgentSession({
    emit: (m) => {
      if (m.type === 'session_info') lastSession = m.session_id;
      if (m.type === 'turn_end') done({ ...(m.error ? { error: m.error } : {}), ...(typeof m.usage?.session_cost_usd === 'number' ? { cost: m.usage.session_cost_usd } : {}) });
    },
    bridge: { call: async (tool, params): Promise<ToolResponse> => ({ id: 'r', ok: true, result: fakeResult(tool, params as Record<string, unknown>, drawing) }), status: () => {} },
    version: 'measure-real',
    workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-real-work-')), // one folder for every drawing, as in the plugin
    skillsDir: path.resolve(here, '..', '..', '..', 'skills'),
    model,
    fallbackModel,
    ...(effort ? { effort } : {}),
    log: (m) => {
      if (/^(usage|turn): /.test(m)) logLines.push(`${new Date().toISOString()} ${scrub(m, key)}`);
    },
  });

  const rows: RealRow[] = [];
  let spent = 0;
  // the CLI's total_cost_usd counts the whole conversation: from 0 for a new chat, from its earlier total on a resume
  let processCost = 0;
  const costOf = new Map<string, number>();
  let biggest = 0.5; // a guess for the first turn
  let chat: string | undefined;
  for (const t of turns) {
    if (spent + biggest * 1.5 > budget) {
      console.log(`STOP before ${t.label}: spent ${spent.toFixed(3)} USD, the next turn could pass the ${budget} USD cap.`);
      break;
    }
    if (t.chat !== chat) {
      if (chat !== undefined && lastSession) sessionOf.set(chat, lastSession);
      if (chat !== undefined) costOf.set(chat, processCost);
      session.switchTo(t.resume ? sessionOf.get(t.resume) : undefined); // a new chat or a resume: a new Claude process
      processCost = t.resume ? costOf.get(t.resume) ?? 0 : 0;
      chat = t.chat;
    }
    drawing = t.drawing;
    const before = logLines.length;
    const ended = new Promise<{ error?: string; cost?: number }>((r) => (done = r));
    session.sendMessage({ type: 'user_message', ...t.message });
    const end = await Promise.race([ended, new Promise<{ error: string }>((r) => setTimeout(() => r({ error: 'timeout 6 min' }), 360_000))]);
    if ('error' in end && end.error === 'timeout 6 min') await session.cancel();
    const cost = 'cost' in end && typeof end.cost === 'number' ? end.cost : undefined;
    const turnCost = cost === undefined ? undefined : cost >= processCost ? cost - processCost : cost;
    if (cost !== undefined) processCost = cost;
    if (turnCost !== undefined) {
      spent += turnCost;
      biggest = Math.max(biggest, turnCost);
    }
    const parsed = parseUsageLog(logLines.slice(before).join('\n'));
    const u = parsed[parsed.length - 1];
    const row: RealRow = {
      ...(u ?? { time: new Date().toISOString(), input: 0, cacheRead: 0, cacheWrite: 0, output: 0, toolSearches: 0 }),
      chat: t.chat, label: t.label,
      ...(turnCost !== undefined ? { costUsd: Math.round(turnCost * 10000) / 10000 } : {}),
      ...(end.error ? { error: scrub(end.error, key).slice(0, 200) } : {}),
    };
    const vis = visibleTokens(row);
    if (vis !== undefined) {
      row.visible = vis;
      row.thinking = Math.max(0, row.output - vis);
    }
    rows.push(row);
    console.log(`${t.label}: input ${row.input}, cache read ${row.cacheRead}, cache write ${row.cacheWrite}, output ${row.output}, requests ${row.requests ?? '?'}, ` +
      `first request read ${row.firstCacheRead ?? '?'} / write ${row.firstCacheWrite ?? '?'}, thinking ~${row.thinking ?? '?'}, cost ${row.costUsd ?? '?'} USD${row.error ? `, error: ${row.error}` : ''}`);
    if (cost === undefined && turns.indexOf(t) === 0) {
      console.log('STOP: the CLI reported no cost, so the cap cannot be kept.');
      break;
    }
  }
  session.close();

  const md = table(rows, spent);
  fs.writeFileSync(path.join(outDir, 'real.md'), md);
  fs.writeFileSync(path.join(outDir, 'real.json'), JSON.stringify({ rows, spentUsd: spent, model, effort: effort ?? 'default' }, null, 1));
  fs.writeFileSync(path.join(outDir, 'usage.log'), logLines.join('\n') + '\n');
  console.log('\n' + md);
  console.log(`\nResults (no key, no request bodies): ${outDir}`);
}

/** Markdown table of the turns, as pasted into the plan. */
export function table(rows: RealRow[], spent: number): string {
  const head = '| Lượt | Bắt đầu | Request | Input | Cache read | Cache write | Output | Nhìn thấy ~ | Suy nghĩ ~ | Request đầu: read / write | USD |';
  const sep = '| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | --- | ---: |';
  const lines = rows.map((r) =>
    `| ${r.label}${r.error ? ' ⚠' : ''} | ${r.start ?? '?'} | ${r.requests ?? '?'} | ${r.input} | ${r.cacheRead} | ${r.cacheWrite} | ${r.output} | ${r.visible ?? '?'} | ${r.thinking ?? '?'} | ${r.firstCacheRead ?? '?'} / ${r.firstCacheWrite ?? '?'} | ${r.costUsd ?? '?'} |`);
  const out = rows.reduce((a, r) => a + r.output, 0);
  const think = rows.reduce((a, r) => a + (r.thinking ?? 0), 0);
  return [head, sep, ...lines, '', `Tổng: ${rows.length} lượt, output ${out}, suy nghĩ ~${think} (${out ? Math.round((think / out) * 100) : 0}% output), chi phí ${spent.toFixed(3)} USD.`].join('\n');
}

const isMain = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (isMain) {
  main().then(
    () => process.exit(0),
    (e: unknown) => {
      console.error(scrub(String((e as Error)?.stack ?? e), process.env.ANTHROPIC_API_KEY ?? ''));
      process.exit(1);
    },
  );
}
