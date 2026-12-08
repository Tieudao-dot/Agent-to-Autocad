import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { AgentSession, pickFallbackModel, sameModel, type QueryFn } from '../src/agent/session.js';

// "Fallback model cannot be the same as the main model": the SDK refused to start any session when the user picked,
// in ⚙ ▸ Model, the model configured as fallback (reported on v0.9.14, present since v0.9.9). The model ids come from
// the plugin's own list and the sidecar's own defaults, so the tests follow them when they change.
const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const settings = fs.readFileSync(path.join(repo, 'plugin', 'ClaudeCAD.Plugin', 'Core', 'PaletteSettings.cs'), 'utf8');
const MODELS = JSON.parse(`[${/Models = \{ ([^}]*) \}/.exec(settings)![1]}]`) as string[];
const index = fs.readFileSync(path.join(repo, 'agent', 'src', 'index.ts'), 'utf8');
const DEFAULT_MODEL = /CLAUDECAD_MODEL \|\| '([^']+)'/.exec(index)![1]!;
const DEFAULT_FALLBACK = /CLAUDECAD_FALLBACK_MODEL \|\| '([^']+)'/.exec(index)![1]!;

const unusedQuery = (() => {
  throw new Error('not started in this test');
}) as unknown as QueryFn;

function session(model: string, fallback: string, log: string[] = []) {
  const workDir = fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-fallback-'));
  return new AgentSession({
    emit: () => {},
    bridge: { call: async (id) => ({ id, ok: true, result: {} }), status: () => {} },
    version: 'test',
    workDir,
    model,
    fallbackModel: fallback,
    log: (m) => log.push(m),
    queryFn: unusedQuery,
  });
}

describe('fallback model never equals the main model', () => {
  it('the plugin offers "" (default) and three models, one of them the configured fallback', () => {
    assert.equal(MODELS[0], '');
    assert.equal(MODELS.length, 4);
    assert.ok(MODELS.includes(DEFAULT_MODEL) && MODELS.includes(DEFAULT_FALLBACK), 'both defaults are in the ⚙ list');
    assert.notEqual(DEFAULT_MODEL, DEFAULT_FALLBACK);
  });

  for (const picked of MODELS) {
    it(`⚙ ▸ Model "${picked || 'Mặc định'}": the session options never pair a model with itself`, async () => {
      const log: string[] = [];
      const s = session(DEFAULT_MODEL, DEFAULT_FALLBACK, log);
      await s.setOptions({ model: picked === '' ? 'default' : picked });
      const o = s.buildOptions();
      const main = picked === '' ? DEFAULT_MODEL : picked;
      assert.equal(o.model, main);
      assert.ok(o.fallbackModel, 'a fallback is still given');
      assert.ok(!sameModel(o.model, o.fallbackModel), `${o.model} / ${o.fallbackModel}`);
      if (picked === DEFAULT_FALLBACK) {
        assert.equal(o.fallbackModel, DEFAULT_MODEL, 'the configured main model becomes the fallback');
        assert.ok(log.some((l) => l.startsWith(`fallback model ${DEFAULT_MODEL} `)), 'logged');
      } else assert.equal(o.fallbackModel, DEFAULT_FALLBACK);
    });
  }

  it('CLAUDECAD_MODEL = CLAUDECAD_FALLBACK_MODEL: no fallback at all', () => {
    for (const m of MODELS.filter(Boolean)) {
      const o = session(m, m).buildOptions();
      assert.equal(o.model, m);
      assert.equal('fallbackModel' in o, false, m);
    }
  });

  it('… also when they differ only in case or spaces', () => {
    const o = session(DEFAULT_FALLBACK, ` ${DEFAULT_FALLBACK.toUpperCase()} `).buildOptions();
    assert.equal('fallbackModel' in o, false);
  });

  it('the configured pair is passed unchanged when it differs', () => {
    const o = session(DEFAULT_MODEL, DEFAULT_FALLBACK).buildOptions();
    assert.equal(o.model, DEFAULT_MODEL);
    assert.equal(o.fallbackModel, DEFAULT_FALLBACK);
  });

  it('pickFallbackModel: rules on its own', () => {
    assert.equal(pickFallbackModel('a', 'b', 'a'), 'b');
    assert.equal(pickFallbackModel('b', 'b', 'a'), 'a');
    assert.equal(pickFallbackModel('b', 'b', 'b'), undefined);
    assert.equal(pickFallbackModel('b', 'b', undefined), undefined);
    assert.equal(pickFallbackModel('a', undefined, 'a'), undefined);
    assert.equal(pickFallbackModel('a', '  ', 'a'), undefined);
    assert.equal(pickFallbackModel(undefined, 'b', 'a'), 'b');
    assert.equal(sameModel('', ''), false);
    assert.equal(sameModel(undefined, undefined), false);
  });
});
