/** What reaches the user's machine and every request (FB-15, FB-18 of docs/sua-loi-0.9.18.md). */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import { describe, it } from 'node:test';
import { AgentSession } from '../src/agent/session.js';

describe('nothing of Claude Code or of our own tooling is shipped along', () => {
  it('the skills built into Claude Code are switched off', () => {
    const s = new AgentSession({ bridge: { call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} }, emit: () => {}, log: () => {}, workDir: '.', version: '0' } as never);
    assert.equal(s.buildOptions().env?.CLAUDE_CODE_DISABLE_BUNDLED_SKILLS, '1');
  });

  it('the measuring scripts are not in the build of the installer', () => {
    const cfg = JSON.parse(fs.readFileSync('tsconfig.build.json', 'utf8')) as { exclude?: string[] };
    assert.ok(cfg.exclude?.includes('src/dev'));
  });
});
