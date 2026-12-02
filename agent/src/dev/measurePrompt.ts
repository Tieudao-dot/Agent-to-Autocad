/**
 * Measures what every request to the Claude API carries (docs/ke-hoach-giam-token-tool.md §1): the tool list as
 * actually sent (per group), the built-in tools and the system prompt. Runs one real AgentSession turn against a
 * local fake API that records the request and answers an error, so it needs no credentials and costs nothing.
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
}

/** Starts the fake API; resolves with the largest request body that carried tools. */
async function capture(run: (baseUrl: string) => Promise<void>): Promise<SentRequest | null> {
  let best: SentRequest | null = null;
  const server = http.createServer((req, res) => {
    let body = '';
    req.on('data', (c: Buffer) => (body += c.toString('utf8')));
    req.on('end', () => {
      try {
        const b = JSON.parse(body) as SentRequest;
        if (b.tools && b.tools.length > (best?.tools?.length ?? 0)) best = b;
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
  return best;
}

export async function main(): Promise<void> {
  const req = await capture(async (baseUrl) => {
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
  console.log(`TOOLS\t${req.tools.length}\t${total}\t\t${tok(total)}`);
  console.log(`SYSTEM PROMPT\t\t${system.length}\t\t${tok(system.length)}`);
  console.log(`EVERY REQUEST\t\t${total + system.length}\t\t${tok(total + system.length)}`);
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
