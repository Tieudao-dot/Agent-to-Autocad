/** FB-16: a new sheet has no printer; printing only when the user asks (the plugin refuses otherwise). */
import assert from 'node:assert/strict';
import { it } from 'node:test';
import { buildTools } from '../src/tools/index.js';

it('the layout tools do not suggest a printer or a print the user did not ask for', () => {
  const tools = buildTools({ call: async () => ({ id: 'x', ok: true, result: {} }), status: () => {} });
  const text = (n: string) => tools.find((t) => t.name === n)!.description;
  assert.match(text('create_layout'), /NO printer[\s\S]*not a request to print/);
  assert.doesNotMatch(text('create_layout'), /default DWG To PDF/);
  assert.match(text('plot_pdf'), /refused otherwise[\s\S]*request_confirmation/);
});
