/** FB-17: another chat tab of the same drawing changed it → Claude is told to read again. */
import assert from 'node:assert/strict';
import { it } from 'node:test';
import { toSdkUserMessage } from '../src/agent/content.js';
import { parsePluginMessage } from '../src/ipc/protocol.js';

it('a drawing changed in another chat tab is announced once per flag, never by default', () => {
  const text = (context: unknown) => JSON.stringify(toSdkUserMessage(parsePluginMessage({ type: 'user_message', text: 'vẽ tiếp', context }) as never));
  assert.match(text({ other_chat_changed: true }), /đoạn chat khác[\s\S]*Read what you need again/);
  assert.doesNotMatch(text({ other_chat_changed: 'x' }), /đoạn chat khác/);
  assert.doesNotMatch(text({}), /đoạn chat khác/);
});
