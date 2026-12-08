/**
 * Việc C of docs/ke-hoach-giam-token-dot-4.md §12: is the fixed start of a request (tools, system prompt, the SDK's
 * reminders) byte-identical between the chats of two drawings and after a resume, up to the prompt cache's
 * breakpoints? Runs ONE AgentSession like the plugin does (one assistant process, chats switched per drawing)
 * against a fake API that only answers "ok", records every request and prints where the requests first differ.
 *
 *   cd agent && npm run build && node dist/dev/compareCachePrefix.js [outDir]
 *
 * The API caches the prompt in the order tools → system → messages; a request reads the cache up to the longest
 * cached prefix that ends at one of its cache_control breakpoints. So a breakpoint is shared between two chats only
 * when everything before it is the same, byte for byte.
 */
import fs from 'node:fs';
import http from 'node:http';
import type { AddressInfo } from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { AgentSession } from '../agent/session.js';
import type { ToolResponse, UserMessage } from '../ipc/protocol.js';

type Body = Record<string, unknown>;
interface Rec {
  label: string;
  body: Body;
}

/** The request as the API reads it for caching: one string per part, in order, with the breakpoints marked. */
function parts(b: Body): Array<{ path: string; text: string; breakpoint: boolean }> {
  const out: Array<{ path: string; text: string; breakpoint: boolean }> = [];
  const add = (p: string, v: unknown) => {
    const o = v as { cache_control?: unknown } | null;
    const bp = !!(o && typeof o === 'object' && 'cache_control' in o && o.cache_control);
    // the breakpoint marker itself is not part of the cached text
    const text = JSON.stringify(v, (k, x) => (k === 'cache_control' ? undefined : x));
    out.push({ path: p, text, breakpoint: bp });
  };
  ((b.tools as unknown[]) ?? []).forEach((t, i) => add(`tools[${i}] ${(t as { name?: string }).name ?? ''}`, t));
  const sys = b.system;
  if (typeof sys === 'string') add('system', sys);
  else ((sys as unknown[]) ?? []).forEach((s, i) => add(`system[${i}]`, s));
  ((b.messages as Array<{ role: string; content: unknown }>) ?? []).forEach((m, i) => {
    // a string is the same prompt as one text block (the CLI writes a block only where it puts a breakpoint)
    if (typeof m.content === 'string') add(`messages[${i}] ${m.role} [0] text`, { type: 'text', text: m.content });
    else (m.content as unknown[]).forEach((c, k) => add(`messages[${i}] ${m.role} [${k}] ${(c as { type?: string }).type ?? ''}`, c));
  });
  return out;
}

const tok = (chars: number) => Math.round(chars / 3.66); // the CLI's own estimate (chars per token)

/** Breakpoints of a request: where they are and how many characters come before them (inclusive). */
function breakpoints(b: Body): Array<{ path: string; chars: number }> {
  let n = 0;
  const out: Array<{ path: string; chars: number }> = [];
  for (const p of parts(b)) {
    n += p.text.length;
    if (p.breakpoint) out.push({ path: p.path, chars: n });
  }
  return out;
}

/** First character where two requests differ, with the part it falls in and a short view of both sides. */
function firstDiff(a: Body, b: Body): { chars: number; path: string; a: string; b: string } | undefined {
  const pa = parts(a);
  const pb = parts(b);
  let n = 0;
  for (let i = 0; i < Math.max(pa.length, pb.length); i++) {
    const x = pa[i];
    const y = pb[i];
    if (!x || !y || x.text !== y.text) {
      const s1 = x?.text ?? '';
      const s2 = y?.text ?? '';
      let k = 0;
      while (k < s1.length && k < s2.length && s1[k] === s2[k]) k++;
      const view = (s: string) => s.slice(Math.max(0, k - 60), k + 140).replace(/\s+/g, ' ');
      return { chars: n + k, path: `${x?.path ?? '(none)'} / ${y?.path ?? '(none)'}`, a: view(s1), b: view(s2) };
    }
    n += x.text.length;
  }
  return undefined;
}

function reply(res: http.ServerResponse, model: unknown, stream: boolean): void {
  const text = 'ok';
  if (!stream) {
    res.writeHead(200, { 'content-type': 'application/json' });
    res.end(JSON.stringify({ id: 'm', type: 'message', role: 'assistant', model, content: [{ type: 'text', text }], stop_reason: 'end_turn', usage: { input_tokens: 1, output_tokens: 1 } }));
    return;
  }
  const ev = [
    { type: 'message_start', message: { id: `msg_${Date.now()}`, type: 'message', role: 'assistant', model, content: [], stop_reason: null, stop_sequence: null, usage: { input_tokens: 10, output_tokens: 1 } } },
    { type: 'content_block_start', index: 0, content_block: { type: 'text', text: '' } },
    { type: 'content_block_delta', index: 0, delta: { type: 'text_delta', text } },
    { type: 'content_block_stop', index: 0 },
    { type: 'message_delta', delta: { stop_reason: 'end_turn', stop_sequence: null }, usage: { output_tokens: 2 } },
    { type: 'message_stop' },
  ];
  res.writeHead(200, { 'content-type': 'text/event-stream' });
  for (const e of ev) res.write(`event: ${e.type}\ndata: ${JSON.stringify(e)}\n\n`);
  res.end();
}

export async function main(): Promise<void> {
  if (process.argv[2]?.endsWith('.json')) {
    // analyse a recorded run again
    console.log(analyse(JSON.parse(fs.readFileSync(process.argv[2], 'utf8')) as Rec[]));
    return;
  }
  for (const k of Object.keys(process.env)) if (/^(CLAUDE|CCR_|ANTHROPIC_|OTEL_)/i.test(k)) delete process.env[k];
  process.env.HOME = fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-home-'));
  const outDir = process.argv[2] ?? fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-cache-'));
  fs.mkdirSync(outDir, { recursive: true });

  let label = '';
  const recs: Rec[] = [];
  const server = http.createServer((req, res) => {
    let body = '';
    req.on('data', (c: Buffer) => (body += c.toString('utf8')));
    req.on('end', () => {
      if (req.url?.includes('count_tokens')) {
        res.writeHead(200, { 'content-type': 'application/json' });
        res.end(JSON.stringify({ input_tokens: tok(body.length) }));
        return;
      }
      let b: Body = {};
      try {
        b = JSON.parse(body) as Body;
      } catch {
        /* not JSON */
      }
      // the main loop's requests carry the tools; the SDK's side requests do not
      if (Array.isArray(b.tools) && b.tools.length > 0 && b.messages) recs.push({ label, body: b });
      reply(res, b.model ?? 'claude-opus-5-5', b.stream !== false);
    });
  });
  await new Promise<void>((r) => server.listen(0, '127.0.0.1', r));
  process.env.ANTHROPIC_BASE_URL = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
  process.env.ANTHROPIC_API_KEY = 'sk-ant-measure';
  process.env.NO_PROXY = process.env.no_proxy = '127.0.0.1,localhost';

  const here = path.dirname(fileURLToPath(import.meta.url));
  let done: () => void = () => {};
  const sessions: string[] = [];
  const session = new AgentSession({
    emit: (m) => {
      if (m.type === 'turn_end') done();
      if (m.type === 'session_info') sessions.push(m.session_id);
    },
    bridge: { call: async (): Promise<ToolResponse> => ({ id: 'c', ok: true, result: {} }), status: () => {} },
    version: 'cache-check',
    workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-work-')), // one folder for every drawing, as in the plugin
    skillsDir: path.resolve(here, '..', '..', '..', 'skills'),
    model: 'claude-opus-5-5',
    fallbackModel: 'claude-sonnet-5-5',
    log: () => {},
  });
  const turn = async (l: string, msg: Omit<UserMessage, 'type'>) => {
    label = l;
    const ended = new Promise<void>((r) => (done = r));
    session.sendMessage({ type: 'user_message', ...msg });
    await Promise.race([ended, new Promise((r) => setTimeout(r, 120_000))]);
    await new Promise((r) => setTimeout(r, 1000));
  };
  const skills = ['ve-kien-truc'];
  await turn('A1 (bản vẽ A, đoạn chat mới)', {
    text: 'Vẽ phòng ngủ 3600 x 4200, tường 220.', drawing: 'NhaPho-A.dwg', skills,
    context: { scale: '1:100', notes: 'Nhà phố 5 tầng, Q.7. Tường bao 220.' },
  });
  await turn('A2 (bản vẽ A, lượt 2 cùng tiến trình)', { text: 'Thêm cửa đi 900.', drawing: 'NhaPho-A.dwg', skills, context: { scale: '1:100' } });
  const sessionA = sessions[sessions.length - 1];
  session.switchTo(undefined);
  await turn('B1 (bản vẽ B, đoạn chat mới)', {
    text: 'Đếm số đối tượng theo layer.', drawing: 'KhoXuong-B.dwg', skills,
    context: { scale: '1:200', notes: 'Kho xưởng, khung thép.' },
  });
  session.switchTo(undefined);
  await turn('C1 (bản vẽ C, đoạn chat mới, bộ skill khác)', {
    text: 'Rà soát cấu trúc bản vẽ.', drawing: 'MEP-C.dwg', skills: ['ve-kien-truc', 'kiem-tra-cau-truc-ban-ve'],
  });
  session.switchTo(sessionA);
  await turn('A3 (quay lại bản vẽ A: resume)', { text: 'Ghi kích thước.', drawing: 'NhaPho-A.dwg', skills, context: { scale: '1:100' } });
  session.close();
  server.close();

  fs.writeFileSync(path.join(outDir, 'requests.json'), JSON.stringify(recs, null, 1));
  console.log(analyse(recs));
  console.log(`requests: ${outDir}/requests.json`);
}

/** Breakpoints of each request, then where pairs of requests first differ and which breakpoints they share. */
export function analyse(recs: Rec[]): string {
  const first = (l: string) => recs.find((r) => r.label === l)?.body;
  const out: string[] = [];
  for (const r of recs) {
    const bps = breakpoints(r.body);
    out.push(`${r.label}: ${parts(r.body).length} parts, breakpoints ${bps.map((b) => `${b.path} @~${tok(b.chars)} tok`).join('; ') || 'none'}`);
  }
  out.push('');
  const pairs: Array<[string, string]> = [
    ['A1 (bản vẽ A, đoạn chat mới)', 'B1 (bản vẽ B, đoạn chat mới)'],
    ['A1 (bản vẽ A, đoạn chat mới)', 'C1 (bản vẽ C, đoạn chat mới, bộ skill khác)'],
    ['A1 (bản vẽ A, đoạn chat mới)', 'A2 (bản vẽ A, lượt 2 cùng tiến trình)'],
    ['A2 (bản vẽ A, lượt 2 cùng tiến trình)', 'A3 (quay lại bản vẽ A: resume)'],
  ];
  for (const [x, y] of pairs) {
    const a = first(x);
    const b = first(y);
    if (!a || !b) {
      out.push(`${x} vs ${y}: missing request`);
      continue;
    }
    const d = firstDiff(a, b);
    const shared = breakpoints(a).filter((bp) => !d || bp.chars <= d.chars);
    out.push(`## ${x} vs ${y}`);
    out.push(d ? `first difference at ~${tok(d.chars)} tok (${d.chars} chars), in ${d.path}` : 'identical');
    out.push(`breakpoints of the first request before it: ${shared.map((s) => `${s.path} @~${tok(s.chars)} tok`).join('; ') || 'none'}`);
    if (d) {
      out.push(`  A: …${d.a}…`);
      out.push(`  B: …${d.b}…`);
    }
    out.push('');
  }
  // the parts that are not the same in every request, by name (what makes the chats' starts differ)
  const named = (b: Body) => new Map(parts(b).filter((p) => !/^messages\[\d+\] (user|assistant)/.test(p.path)).map((p) => [p.path, p.text]));
  const all = recs.filter((r, i) => recs.findIndex((q) => q.label === r.label) === i).map((r) => ({ label: r.label, m: named(r.body) }));
  out.push('## Parts other than the chat itself that differ between the first requests of the turns');
  const keys = new Set(all.flatMap((x) => [...x.m.keys()]));
  for (const k of keys) {
    const vals = new Set(all.map((x) => x.m.get(k) ?? '(none)'));
    if (vals.size > 1) out.push(`${k}: ${vals.size} versions (${all.map((x) => `${x.label.slice(0, 2)} ${x.m.get(k)?.length ?? 0} chars`).join(', ')})`);
  }
  return out.join('\n');
}

const isMain = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (isMain) {
  main().then(
    () => process.exit(0),
    (e) => {
      console.error(e);
      process.exit(1);
    },
  );
}
