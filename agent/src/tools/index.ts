import { createSdkMcpServer } from '@anthropic-ai/claude-agent-sdk';
import type { SidecarToPlugin } from '../ipc/protocol.js';
import { interactionTools } from './interaction.js';
import type { AnyTool, ToolBridge } from './common.js';
import { advancedTools } from './advanced.js';
import { annotationTools } from './annotation.js';
import { batchTools } from './batch.js';
import { blockTools } from './blocks.js';
import { captureTools } from './capture.js';
import { drawTools } from './draw.js';
import { editTools } from './edit.js';
import { extraTools } from './extras.js';
import { layerTools } from './layers.js';
import { layoutTools } from './layouts.js';
import { modifyTools } from './modify.js';
import { queryTools } from './query.js';
import { snapTools } from './snap.js';
import { styleTools } from './styles.js';
import { verifyTools } from './verify.js';
import { systemTools } from './system.js';
import { viewTools } from './view.js';
import { wallGridTools } from './wallgrid.js';

export const MCP_SERVER_NAME = 'claudecad';

/** Every ClaudeCAD tool, in the order Claude sees them. */
export function buildTools(bridge: ToolBridge): AnyTool[] {
  return [
    ...queryTools(bridge),
    ...verifyTools(bridge),
    ...snapTools(bridge),
    ...batchTools(bridge),
    ...drawTools(bridge),
    ...layerTools(bridge),
    ...modifyTools(bridge),
    ...editTools(bridge),
    ...wallGridTools(bridge),
    ...extraTools(bridge),
    ...annotationTools(bridge),
    ...blockTools(bridge),
    ...styleTools(bridge),
    ...viewTools(bridge),
    ...captureTools(bridge),
    ...layoutTools(bridge),
    ...advancedTools(bridge),
    ...systemTools(bridge),
  ];
}

/** emit: palette messages of the local tools (confirmation / plan / suggestion / skill draft cards). */
export function createCadServer(bridge: ToolBridge, version: string, emit?: (msg: SidecarToPlugin) => void) {
  return createSdkMcpServer({
    name: MCP_SERVER_NAME,
    version,
    tools: [...buildTools(bridge), ...(emit ? interactionTools(emit) : [])],
  });
}
