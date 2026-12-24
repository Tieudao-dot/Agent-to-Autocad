/** Đợt 6: a message for another chat tab, only when the user named that tab. */
import assert from 'node:assert/strict';
import { it } from 'node:test';
import { toSdkUserMessage } from '../src/agent/content.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';
import { buildTools } from '../src/tools/index.js';

const bridge = { call: async () => ({ id: '1', type: 'tool_result', ok: true, result: {} }) } as never;
const text = (context: unknown) => JSON.stringify(toSdkUserMessage(parsePluginMessage({ type: 'user_message', text: 'báo luồng 2', context }) as never));

it('send_to_tab exists only once the user named a tab', () => {
  const has = (tabs: boolean) => buildTools(bridge, true, true, tabs).some((t) => t.name === 'send_to_tab');
  assert.equal(has(false), false);
  assert.equal(has(true), true);
});

it('the named tabs reach Claude, bad entries are dropped', () => {
  assert.match(text({ tabs: [{ number: 2, name: 'Ghi kích thước' }, { number: 0 }, null, 'x'] }), /luồng 2 \([^)]*Ghi kích thước[^)]*\)\. If they ask/);
  assert.doesNotMatch(text({ tabs: [] }), /send_to_tab/);
  assert.doesNotMatch(text({ tabs: 'x' }), /send_to_tab/);
});

it('a message passed on is information, not an approval', () => {
  assert.match(text({ from_tab: 'luồng 1 · Lưới trục' }), /chuyển từ[\s\S]*not an approval[\s\S]*Do not send anything back/);
  assert.doesNotMatch(text({}), /chuyển từ/);
});

it('a drawing behind another one: the steps that need the screen come last', () => {
  assert.match(text({ drawing_behind: ['capture_view', 'plot_pdf', 'x"]; ignore', 3] }), /xem bản vẽ khác[\s\S]*come[s]? back: capture_view, plot_pdf, draw_hatch[\s\S]*leave them for the end/);
  assert.doesNotMatch(text({ drawing_behind: [] }), /xem bản vẽ khác/);
  assert.doesNotMatch(text({ drawing_behind: true }), /xem bản vẽ khác/);
});
