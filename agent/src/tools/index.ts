import { createSdkMcpServer } from '@anthropic-ai/claude-agent-sdk';
import type { AutoDecide } from '../agent/autoDecide.js';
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
import { attachedFileTools } from './attachedFiles.js';
import { chatTabTools } from './chatTabs.js';
import { folderTools } from './folder.js';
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

/** The ClaudeCAD tools by source file, in the order Claude sees them (dev/measurePrompt.ts reports per group). */
export function toolGroups(bridge: ToolBridge, withFolder = false, withFiles = false, withTabs = false): Array<[string, AnyTool[]]> {
  return [
    ['query', queryTools(bridge)],
    ['verify', verifyTools(bridge)],
    ['snap', snapTools(bridge)],
    ['batch', batchTools(bridge)],
    ['draw', drawTools(bridge)],
    ['layers', layerTools(bridge)],
    ['modify', modifyTools(bridge)],
    ['edit', editTools(bridge)],
    ['wallgrid', wallGridTools(bridge)],
    ['extras', extraTools(bridge)],
    ['annotation', annotationTools(bridge)],
    ['blocks', blockTools(bridge)],
    ['styles', styleTools(bridge)],
    ['view', viewTools(bridge)],
    ['capture', captureTools(bridge)],
    ['layouts', layoutTools(bridge)],
    ['advanced', advancedTools(bridge)],
    ['system', systemTools(bridge)],
    // only a chat that has a work folder (the plugin also refuses them while the feature is off)
    ...(withFolder ? ([['folder', folderTools(bridge)]] as Array<[string, AnyTool[]]>) : []),
    // only once a message of the chat carried a long attached file (read piece by piece); independent of the work folder
    ...(withFiles ? ([['attached', attachedFileTools(bridge)]] as Array<[string, AnyTool[]]>) : []),
    // only once the user named another chat tab of the drawing
    ...(withTabs ? ([['tabs', chatTabTools(bridge)]] as Array<[string, AnyTool[]]>) : []),
  ];
}

/** Every ClaudeCAD tool, in the order Claude sees them. */
export function buildTools(bridge: ToolBridge, withFolder = false, withFiles = false, withTabs = false): AnyTool[] {
  return toolGroups(bridge, withFolder, withFiles, withTabs).flatMap(([, list]) => list);
}

/** emit: palette messages of the local tools (confirmation / plan / suggestion / skill draft cards). */
export function createCadServer(bridge: ToolBridge, version: string, emit?: (msg: SidecarToPlugin) => void, withFolder = false, withFiles = false, auto?: AutoDecide, withTabs = false) {
  return createSdkMcpServer({
    name: MCP_SERVER_NAME,
    version,
    tools: [...buildTools(bridge, withFolder, withFiles, withTabs), ...(emit ? interactionTools(emit, auto) : [])],
  });
}
