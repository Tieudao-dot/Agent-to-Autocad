import { z } from 'zod';
import { cadTool, type AnyTool, type ToolBridge } from './common.js';

export const SEND_TO_TAB = 'send_to_tab';

/**
 * Passing a message to another chat tab of the drawing (docs/spec-lam-viec-song-song.md, đợt 6). Only at the user's request: the plugin
 * refuses a tab the user did not name in the message they typed. Loaded once a message of the chat named a tab (session.ts).
 */
export function chatTabTools(b: ToolBridge): AnyTool[] {
  return [
    cadTool(
      b,
      SEND_TO_TAB,
      'Pass one message to another chat tab ("luồng") of this drawing, or of another open drawing. Only when the user asks for it in this message and names that tab; the ' +
        'plugin refuses anything else. text: short Vietnamese, complete by itself (the other chat does not know this one): the facts, numbers, ' +
        'layers, handles it needs. It runs there as its own message after this turn. Never send a reply back, never pass on an approval.',
      {
        tab: z.number().int().min(1).describe('Tab number as given in the message.'),
        file: z.string().max(200).optional().describe('Drawing of that tab, only when the message gives one.'),
        text: z.string().min(1).max(4000),
      },
    ),
  ];
}
