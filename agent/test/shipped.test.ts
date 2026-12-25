/** What reaches the user's machine and every request (FB-15, FB-18 of docs/sua-loi-0.9.18.md). */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { query } from '@anthropic-ai/claude-agent-sdk';
import { AgentSession } from '../src/agent/session.js';

const agentDir = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..');

describe('nothing of Claude Code or of our own tooling is shipped along', () => {
  it('a real session lists the skills of the plugin and no others', { timeout: 60_000 }, async () => {
    const workDir = fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-skills-'));
    const s = new AgentSession({
      bridge: { call: async (id) => ({ id, ok: true, result: {} }), status: () => {} },
      emit: () => {},
      log: () => {},
      workDir,
      skillsDir: path.resolve(agentDir, '..', 'skills'),
      version: 'test',
      model: 'test',
    });
    const options = s.buildOptions();
    // the process starts and says what it has loaded; nothing is sent anywhere (no key, nobody at that address)
    options.env = { ...options.env, CLAUDE_CONFIG_DIR: workDir, ANTHROPIC_API_KEY: 'none', ANTHROPIC_BASE_URL: 'http://127.0.0.1:9' };
    options.persistSession = false;
    const stop = new AbortController();
    options.abortController = stop;
    let skills: string[] | undefined;
    try {
      for await (const m of query({ prompt: 'x', options })) {
        if (m.type !== 'system' || m.subtype !== 'init') continue;
        skills = m.skills;
        break;
      }
    } finally {
      stop.abort();
    }
    assert.ok(skills, 'the session did not say what it loaded');
    assert.ok(skills.length > 0, 'the skills of the plugin are missing');
    assert.deepEqual(skills.filter((x) => !x.startsWith('claudecad')), []);
  });

  it('the measuring scripts are not in the build of the installer', () => {
    const cfg = JSON.parse(fs.readFileSync(path.join(agentDir, 'tsconfig.build.json'), 'utf8')) as { exclude?: string[] };
    assert.ok(cfg.exclude?.includes('src/dev'));
  });
});
