import { tool, type SdkMcpToolDefinition } from '@anthropic-ai/claude-agent-sdk';
import { z } from 'zod';
import { summarizeResult } from '../agent/content.js';
import type { ToolResponse } from '../ipc/protocol.js';
import { ALWAYS_LOADED } from './core.js';

/** What a tool body needs: forward the call to the plugin and report status to the palette. */
export interface ToolStatusExtra {
  ms?: number;
  summary?: string;
  error?: string;
  handles?: string[];
}

export interface ToolBridge {
  call(tool: string, params: Record<string, unknown>): Promise<ToolResponse>;
  status(tool: string, state: 'running' | 'done' | 'error', extra?: ToolStatusExtra): void;
}

export type AnyTool = SdkMcpToolDefinition<any>;

/** Handle lists (upper case) of a value, or undefined when it is not an array of strings. */
function handleSet(v: unknown): Set<string> | undefined {
  if (!Array.isArray(v) || v.length === 0 || !v.every((h) => typeof h === 'string')) return undefined;
  return new Set((v as string[]).map((h) => h.toUpperCase()));
}

/**
 * Claude's copy of a tool result (docs/ke-hoach-giam-token-dot-4.md §10, việc A): a call given `handles[]` that
 * returns exactly those handles again (move / erase / set_entity_props / edit_text on 180 texts...) gets a count
 * instead of the list Claude just sent. Handles of new objects, a different subset (join → the polyline, union →
 * the base) and every other field stay. The palette, the self-check and the turn's records read the plugin's own
 * result, untouched. batch_execute does the same per call and rebuilds its top-level list from what is left.
 */
export function resultForClaude(tool: string, params: Record<string, unknown> | undefined, result: unknown): unknown {
  if (!result || typeof result !== 'object' || Array.isArray(result) || !params) return result;
  const r = result as Record<string, unknown>;
  if (tool === 'batch_execute' && Array.isArray(params.calls) && Array.isArray(r.results)) {
    const calls = params.calls as Array<{ tool?: unknown; params?: unknown } | undefined>;
    let changed = false;
    const all: unknown[] = [];
    const results = (r.results as unknown[]).map((x, i) => {
      const e = x as Record<string, unknown> | undefined;
      const c = calls[typeof e?.index === 'number' ? e.index : i];
      if (!e || e.ok !== true || !c || typeof c.tool !== 'string') return x;
      const res = resultForClaude(c.tool, c.params as Record<string, unknown> | undefined, e.result);
      if (res !== e.result) changed = true;
      const hs = (res as Record<string, unknown> | undefined)?.handles;
      if (Array.isArray(hs)) all.push(...hs);
      return res === e.result ? x : { ...e, result: res };
    });
    if (!changed) return result;
    const out: Record<string, unknown> = { ...r, results };
    if (all.length > 0) out.handles = all;
    else delete out.handles;
    return out;
  }
  const given = handleSet(params.handles);
  const returned = handleSet(r.handles);
  if (!given || !returned || given.size !== returned.size || [...returned].some((h) => !given.has(h))) return result;
  const n = (r.handles as unknown[]).length;
  const out: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(r)) if (k !== 'handles') out[k] = v;
  if (typeof out.count !== 'number' && typeof out.erased !== 'number' && typeof out.modified !== 'number') out.count = n;
  return out;
}

/**
 * MCP result for Claude. Successful results are compact JSON (handle lists Claude itself sent are not repeated,
 * see resultForClaude); errors carry the code.
 */
export function toCallToolResult(resp: ToolResponse, tool?: string, params?: Record<string, unknown>) {
  if (resp.ok) {
    const result = tool ? resultForClaude(tool, params, resp.result) : resp.result;
    return { content: [{ type: 'text' as const, text: JSON.stringify(result ?? {}) }] };
  }
  return {
    content: [{ type: 'text' as const, text: `ERROR ${resp.error.code}: ${resp.error.message}` }],
    isError: true,
  };
}

/** Removes undefined values so the plugin only sees parameters Claude actually set. */
export function clean(args: Record<string, unknown>): Record<string, unknown> {
  const out: Record<string, unknown> = {};
  for (const [k, v] of Object.entries(args)) if (v !== undefined) out[k] = v;
  return out;
}

/**
 * Declares a ClaudeCAD tool whose body only forwards the call over the pipe and
 * waits for the result (spec §5).
 */
export function cadTool<Shape extends z.ZodRawShape>(
  bridge: ToolBridge,
  name: string,
  description: string,
  shape: Shape,
  opts: { readOnly?: boolean; destructive?: boolean } = {},
): AnyTool {
  return tool<Shape>(
    name,
    description,
    shape,
    async (args) => {
      bridge.status(name, 'running');
      const t0 = Date.now();
      const params = clean(args as Record<string, unknown>);
      const resp = await bridge.call(name, params);
      const ms = Date.now() - t0;
      if (resp.ok) bridge.status(name, 'done', { ms, ...summarizeResult(name, resp.result) });
      else bridge.status(name, 'error', { ms, error: `${resp.error.code}: ${resp.error.message}`.slice(0, 300) });
      return toCallToolResult(resp, name, params);
    },
    {
      annotations: {
        readOnlyHint: opts.readOnly ?? false,
        destructiveHint: opts.destructive ?? false,
        openWorldHint: false,
      },
      // the rest is deferred behind ToolSearch (core.ts)
      alwaysLoad: ALWAYS_LOADED.has(name),
    },
  ) as unknown as AnyTool;
}

// ------------------------------------------------------------------ shared schemas

/** Plain coordinates [x, y] / [x, y, z]. */
export const xy = z.array(z.number()).min(2).max(3);

/** Kinds of object snap a point reference can use (VerifyRules / SnapRules.Kinds in the plugin). */
export const SNAP_KINDS = ['end', 'mid', 'cen', 'int', 'per', 'nea', 'ins'] as const;

/**
 * A point given by reference to objects (docs/ke-hoach-tu-kiem.md §9): the plugin computes it like AutoCAD's
 * object snaps, so coordinates are never added up by hand. Only "snap" is declared here (every point parameter
 * repeats this schema, so it stays tiny); the plugin validates "of", "near", "offset" and "from" with clear
 * errors, and the system prompt explains the format once ("# Snapping").
 */
export const snapRef = z.looseObject({ snap: z.string() });

/**
 * A point: [x, y] / [x, y, z] in mm, or a snap reference. Every point parameter repeats this schema (102 of them),
 * so its JSON schema is only a short description; the format is explained once in the system prompt
 * ("# Parameter conventions") and still checked here (docs/ke-hoach-giam-token-tool.md, P1).
 */
export const point = z
  .any()
  .refine((v) => xy.safeParse(v).success || snapRef.safeParse(v).success, {
    message: 'A point is [x, y] (mm, WCS) or a snap reference {"snap": "end", "of": "2F4A", ...}.',
  })
  .describe('[x,y] or snap');

/** `what` is only kept for the callers' readability: the schema carries no description (see `point`). */
export const points = (min: number, _what = 'points') => z.array(point).min(min);

export const handle = z
  .string()
  .regex(/^[0-9A-Fa-f]{1,16}$/);

export const handles = z.array(handle).min(1);

/** ACI 1-255 or "bylayer" / "byblock" (the meaning is in the system prompt, "# Parameter conventions"). */
export const color = z.union([z.number().int().min(0).max(256), z.enum(['bylayer', 'byblock'])]);

/** Degrees, counter-clockwise from +X (system prompt); the description only names the angle. */
export const angle = (what = 'Angle') => z.number().describe(what);

/**
 * Optional properties every drawing tool accepts (spec §7). 35 tools repeat them, so they carry no descriptions:
 * the system prompt explains them once ("# Parameter conventions"; docs/ke-hoach-giam-token-tool.md, P1).
 */
export const entityProps = {
  layer: z.string().optional(),
  color: color.optional(),
  linetype: z.string().optional(),
  lineweight: z.union([z.number().min(0).max(211), z.enum(['bylayer', 'byblock', 'default'])]).optional(),
  layout: z.string().optional(),
};
