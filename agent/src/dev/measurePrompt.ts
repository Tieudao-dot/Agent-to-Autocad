/**
 * Measures what every request to the Claude API carries (docs/ke-hoach-giam-token-tool.md §1): the tool list as
 * actually sent (per group), the built-in tools, the names of the deferred tools (P3) and the system prompt. Runs one
 * real AgentSession turn against a local fake API that records the requests and answers an error, so it needs no
 * credentials and costs nothing. The fake error makes the CLI retry without deferred tools: that retry is reported
 * apart as the fallback (what a request costs when the API refuses tool search).
 *
 *   npm run build && node dist/dev/measurePrompt.js
 *
 * Tokens are an estimate (characters / 3.66, the ratio measured on this tool list with Anthropic's public
 * tokenizer); characters are exact.
 */
import fs from 'node:fs';
import http from 'node:http';
import type { AddressInfo } from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import { AgentSession } from '../agent/session.js';
import { toolGroups, MCP_SERVER_NAME } from '../tools/index.js';

const CHARS_PER_TOKEN = 3.66;

interface SentTool {
  name: string;
  description?: string;
  input_schema?: unknown;
  defer_loading?: boolean;
}
interface SentRequest {
  tools?: SentTool[];
  system?: Array<{ text: string }> | string;
  messages?: unknown[];
}

/** Starts the fake API; resolves with the requests that carried tools, in order. */
async function capture(run: (baseUrl: string) => Promise<void>): Promise<SentRequest[]> {
  const sent: SentRequest[] = [];
  const server = http.createServer((req, res) => {
    let body = '';
    req.on('data', (c: Buffer) => (body += c.toString('utf8')));
    req.on('end', () => {
      try {
        const b = JSON.parse(body) as SentRequest;
        if (b.tools && b.tools.length > 0) sent.push(b);
      } catch {
        // not JSON (certificate / probe requests)
      }
      res.writeHead(400, { 'content-type': 'application/json' });
      res.end(JSON.stringify({ type: 'error', error: { type: 'invalid_request_error', message: 'measured' } }));
    });
  });
  await new Promise<void>((r) => server.listen(0, '127.0.0.1', r));
  const port = (server.address() as AddressInfo).port;
  try {
    await run(`http://127.0.0.1:${port}`);
  } finally {
    server.close();
  }
  return sent;
}

/** The text listing the deferred tools by name (a system reminder inside the messages); "" when none. */
function deferredList(req: SentRequest): string {
  const texts: string[] = [];
  const walk = (v: unknown): void => {
    if (typeof v === 'string') {
      if (v.includes('deferred tools') && v.includes(`mcp__${MCP_SERVER_NAME}__`)) texts.push(v);
    } else if (Array.isArray(v)) v.forEach(walk);
    else if (v && typeof v === 'object') Object.values(v).forEach(walk);
  };
  walk(req.messages ?? []);
  // only the block itself: from its first line to the last tool name
  return texts
    .map((t) => {
      const start = t.lastIndexOf('\n', t.indexOf('deferred tools')) + 1;
      const names = [...t.matchAll(new RegExp(`mcp__${MCP_SERVER_NAME}__[a-z0-9_]+`, 'g'))];
      const last = names[names.length - 1];
      return last ? t.slice(start, (last.index ?? 0) + last[0].length) : '';
    })
    .join('\n');
}

export async function main(): Promise<void> {
  const sent = await capture(async (baseUrl) => {
    process.env.ANTHROPIC_BASE_URL = baseUrl;
    process.env.ANTHROPIC_API_KEY = 'sk-ant-measure';
    process.env.NO_PROXY = process.env.no_proxy = '127.0.0.1,localhost';
    const here = path.dirname(fileURLToPath(import.meta.url));
    let done!: () => void;
    const ended = new Promise<void>((r) => (done = r));
    const session = new AgentSession({
      emit: (m) => {
        if (m.type === 'turn_end') done();
      },
      bridge: { call: async () => ({ id: 'm', ok: true, result: {} }), status: () => {} },
      version: 'measure',
      workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-measure-')),
      skillsDir: path.resolve(here, '..', '..', '..', 'skills'),
      model: process.env.CLAUDECAD_MODEL || 'claude-opus-5-5',
      fallbackModel: process.env.CLAUDECAD_FALLBACK_MODEL || 'claude-sonnet-5-5',
      log: () => {},
    });
    session.send('vẽ một đường thẳng', 'measure.dwg');
    await Promise.race([ended, new Promise((r) => setTimeout(r, 90_000))]);
    session.close();
  });
  const req = sent[0];
  if (!req?.tools) {
    console.error('No request with tools was captured.');
    process.exit(1);
  }

  const owner = new Map<string, string>();
  for (const [group, list] of toolGroups({ call: async () => ({ id: '', ok: true, result: {} }), status: () => {} }))
    for (const t of list) owner.set(t.name, group);
  const prefix = `mcp__${MCP_SERVER_NAME}__`;
  const rows = new Map<string, { n: number; chars: number; desc: number; deferred: number }>();
  for (const t of req.tools) {
    const name = t.name.startsWith(prefix) ? t.name.slice(prefix.length) : t.name;
    const group = owner.get(name) ?? (t.name.startsWith('mcp__') ? 'interaction (cards)' : 'built-in (SDK)');
    const r = rows.get(group) ?? { n: 0, chars: 0, desc: 0, deferred: 0 };
    r.n++;
    r.chars += JSON.stringify(t).length;
    r.desc += (t.description ?? '').length;
    if (t.defer_loading) r.deferred++;
    rows.set(group, r);
  }
  const tok = (c: number) => Math.round(c / CHARS_PER_TOKEN);
  const sorted = [...rows.entries()].sort((a, b) => b[1].chars - a[1].chars);
  console.log('group\ttools\tchars\tdescriptions\t~tokens');
  let total = 0;
  for (const [g, r] of sorted) {
    total += r.chars;
    console.log(`${g}\t${r.n}${r.deferred ? ` (${r.deferred} deferred)` : ''}\t${r.chars}\t${r.desc}\t${tok(r.chars)}`);
  }
  const system = Array.isArray(req.system) ? req.system.map((s) => s.text).join('\n') : (req.system ?? '');
  const names = deferredList(req);
  const fixed = total + names.length + system.length;
  console.log(`TOOLS SENT\t${req.tools.length}\t${total}\t\t${tok(total)}`);
  console.log(`DEFERRED NAMES\t${(names.match(/mcp__/g) ?? []).length}\t${names.length}\t\t${tok(names.length)}`);
  console.log(`SYSTEM PROMPT\t\t${system.length}\t\t${tok(system.length)}`);
  console.log(`EVERY REQUEST\t\t${fixed}\t\t${tok(fixed)}`);
  const full = sent.reduce<SentRequest | null>((m, r) => ((r.tools?.length ?? 0) > (m?.tools?.length ?? 0) ? r : m), null);
  if (full && full !== req && full.tools) {
    const c = JSON.stringify(full.tools).length + system.length;
    console.log(`(fallback if the API refuses tool search: ${full.tools.length} tools, ${c} characters, ~${tok(c)} tokens)`);
  }
}

const isMain = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (isMain) {
  main().then(
    () => process.exit(0),
    (e: unknown) => {
      console.error(e);
      process.exit(1);
    },
  );
}
