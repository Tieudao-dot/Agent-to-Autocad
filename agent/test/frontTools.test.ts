/** Đợt 2: every tool of the plugin is sorted into "runs behind another drawing" or "waits for the user to come back". */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { ToolRpc } from '../src/ipc/rpc.js';

const plugin = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..', 'plugin', 'ClaudeCAD.Plugin');

it('no registered tool is missing from FrontTools', () => {
  const src = fs.readFileSync(path.join(plugin, 'Core/FrontTools.cs'), 'utf8');
  const listed = new Set(['Background', 'Front', 'NoDrawing'].flatMap((f) => {
    const m = src.match(new RegExp(`string\\[\\] ${f}\\s*=\\s*\\{([^}]*)\\}`));
    assert.ok(m, f);
    return [...m![1]!.matchAll(/"([a-z_]+)"/g)].map((x) => x[1]!);
  }));
  const dir = path.join(plugin, 'Drawing');
  const registered = new Set<string>();
  for (const f of fs.readdirSync(dir)) {
    if (f === 'DrawingHistory.cs') continue;
    const s = fs.readFileSync(path.join(dir, f), 'utf8');
    for (const m of s.matchAll(/d\.Register\((?:new ToolDef\()?"([a-z_]+)"/g)) registered.add(m[1]!);
  }
  assert.ok(registered.size > 80, String(registered.size));
  assert.deepEqual([...registered].filter((n) => !listed.has(n)), []);
});

it('a call waiting for the user to come back does not time out, and the clock starts again afterwards', async () => {
  let id = '';
  const rpc = new ToolRpc((m) => { id = m.id; return true; }, 30);
  const call = rpc.call('capture_view', {}, 30);
  rpc.hold(id, true);
  await new Promise((r) => setTimeout(r, 80));
  assert.equal(rpc.pendingCount, 1);
  rpc.hold(id, false);
  const r = await call;
  assert.equal(r.ok, false);
  assert.equal((r as { error: { code: string } }).error.code, 'TIMEOUT');
  rpc.hold('nope', true);
});
