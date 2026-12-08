/**
 * Measures what typical chat turns cost in tokens (docs/ke-hoach-giam-token-dot-4.md): the fixed part of every
 * request, the conversation history, tool results, images, skills and the per-message preamble, with and without
 * the prompt cache. Runs the real AgentSession (real CLI, real tools, real hooks) against a local fake API that
 * answers with a script of tool calls, while a fake plugin returns results of realistic size. No credentials, no
 * cost.
 *
 *   npm run build && node dist/dev/measureTurns.js [outDir]
 *
 * Tokens: Anthropic's public tokenizer when it is installed (`npm i --no-save @anthropic-ai/tokenizer`, an older
 * tokenizer: current models count roughly 1-1.35x as many), else characters / 3.66. Images: width x height / 750.
 */
import fs from 'node:fs';
import http from 'node:http';
import type { AddressInfo } from 'node:net';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import zlib from 'node:zlib';
import type { Query } from '@anthropic-ai/claude-agent-sdk';
import { AgentSession } from '../agent/session.js';
import type { ToolResponse, UserMessage } from '../ipc/protocol.js';

// ------------------------------------------------------------------ prices (relative to one uncached input token)

/** Claude Opus 5.5: cache read 0.05x, 1-hour cache write 2x (the CLI caches with a 1-hour TTL), output 5x. */
const PRICE = { read: 0.05, write: 2, output: 5 };

// ------------------------------------------------------------------ token counting

let countTokens: (s: string) => number = (s) => Math.round(s.length / 3.66);
let tokenizerName = 'characters / 3.66';
async function loadTokenizer(): Promise<void> {
  try {
    const name = '@anthropic-ai/tokenizer';
    const m = (await import(name)) as { countTokens: (s: string) => number };
    countTokens = m.countTokens;
    tokenizerName = '@anthropic-ai/tokenizer (older tokenizer: current models ~1-1.35x)';
  } catch {
    // not installed: keep the character estimate
  }
}

// ------------------------------------------------------------------ fake drawing results of realistic size

const H = (i: number) => (0x2a0 + i).toString(16).toUpperCase();
/**
 * Result formats: MEASURE_FORMAT=old = up to 0.9.12 / T4 not done (numbers to 1e-6, every layer field, 200 entities,
 * 50 layers by count); otherwise T4 of docs/ke-hoach-giam-token-dot-4.md (0.1, defaults left out, 50 entities, top 30).
 */
const OLD = process.env.MEASURE_FORMAT === 'old';
const num = (x: number) => (OLD ? Math.round(x * 1e6) / 1e6 : Math.round(x * 10) / 10);
const pt = (i: number) => [num(1000.123457 + i * 137.512381), num(2000.654321 + i * 91.318273)];
const byLayer = (layers: string[], total: number, cut: number) => {
  const all = layers.map((l, i) => [l, Math.max(1, Math.round(total / (i + 2)))] as const);
  if (OLD) return { by_layer: Object.fromEntries(all.slice(0, cut)) };
  const rest = all.slice(30);
  return { by_layer: Object.fromEntries(all.slice(0, 30)), ...(rest.length ? { by_layer_more: { layers: rest.length, entities: rest.reduce((n, [, c]) => n + c, 0), note: `30 of ${all.length} layers listed (the largest); ${rest.length} more. Call count_entities with all_layers: true for every layer.` } } : {}) };
};

export interface Drawing {
  layers: string[];
  entities: number;
  blocks: number;
}

function layerNames(n: number): string[] {
  const base = ['0', 'Defpoints', 'A-WALL', 'A-WALL-EXT', 'A-DOOR', 'A-WIND', 'A-AXIS', 'A-DIM', 'A-TEXT', 'A-FURN', 'A-HATCH', 'A-COL'];
  const out = base.slice(0, Math.min(n, base.length));
  for (let i = out.length; i < n; i++) out.push(`XREF-KC|${['S', 'M', 'E', 'P'][i % 4]}-${['BEAM', 'SLAB', 'DUCT', 'PIPE', 'CABLE', 'GRID'][i % 6]}-${i}`);
  return out;
}

export function fakeResult(tool: string, params: Record<string, unknown>, d: Drawing): unknown {
  switch (tool) {
    case 'get_drawing_info':
      return {
        drawing: 'du-an.dwg', path: 'D:\\Du an\\Nha pho\\du-an.dwg', units: 'millimeters', insunits: 4, measurement: 'metric',
        entity_count: d.entities,
        by_type: { LINE: Math.round(d.entities * 0.45), LWPOLYLINE: Math.round(d.entities * 0.2), INSERT: Math.round(d.entities * 0.1), TEXT: Math.round(d.entities * 0.1), DIMENSION: Math.round(d.entities * 0.08), ARC: Math.round(d.entities * 0.05), HATCH: Math.round(d.entities * 0.02) },
        ...byLayer(d.layers, d.entities, 50),
        extents: { min: [0, 0], max: [42000, 28000] }, current_layer: '0', current_text_style: 'Standard', current_dim_style: 'ISO-25',
        layer_count: d.layers.length, block_definition_count: d.blocks, ltscale: 1, dimscale: 1, textsize: 2.5, modified: false,
      };
    case 'list_layers':
      return {
        count: d.layers.length, current: '0',
        ...(OLD ? {} : { defaults: 'Fields at their default are left out: on, not frozen, not locked, plottable, not current, linetype Continuous, lineweight default.' }),
        layers: d.layers.map((name, i) => {
          const full: Record<string, unknown> = { name, color: (i % 9) + 1, linetype: i % 5 === 0 ? 'DASHED' : 'Continuous', lineweight: i % 3 === 0 ? 0.25 : 'default', on: i % 17 !== 5, frozen: i % 23 === 7, locked: false, plottable: name !== 'Defpoints', current: name === '0' };
          if (OLD) return full;
          const def: Record<string, unknown> = { linetype: 'Continuous', lineweight: 'default', on: true, frozen: false, locked: false, plottable: true, current: false };
          return Object.fromEntries(Object.entries(full).filter(([k, v]) => def[k] !== v));
        }),
      };
    case 'list_block_defs':
      return {
        count: d.blocks,
        blocks: Array.from({ length: d.blocks }, (_, i) => {
          const tags = Array.from({ length: i % 7 === 0 ? 14 : i % 4 }, (_, k) => `TAG_${k}`);
          return { name: `KH-${['CUA', 'COT', 'DEN', 'OCAM', 'WC', 'BAN'][i % 6]}-${i}`, entities: 4 + (i % 30), references: i % 17, ...(tags.length ? (OLD || tags.length <= 8 ? { attribute_tags: tags } : { attribute_count: tags.length, attribute_tags: tags.slice(0, 8) }) : {}), ...(i % 5 === 0 ? { dynamic: true } : {}) };
        }),
      };
    case 'list_styles':
      return { text_styles: ['Standard', 'KT-ARIAL', 'ROMANS', 'VNI-TIMES'].map((n) => ({ name: n, font: n === 'Standard' ? 'txt.shx' : 'arial.ttf', height: 0, width_factor: 0.85 })), dim_styles: ['ISO-25', 'KT-100', 'KT-50'].map((n) => ({ name: n, scale: 100, text_height: 2.5 })) };
    case 'list_layouts':
      return { current: 'Model', layouts: ['A3-01', 'A3-02', 'A1-MB'].map((n, i) => ({ name: n, paper: 'ISO A3 (420.00 x 297.00 MM)', viewports: i + 1 })) };
    case 'list_xrefs':
      return { count: 2, xrefs: [{ name: 'KC', path: '..\\KC\\kc.dwg', type: 'overlay', status: 'Resolved', references: 1 }, { name: 'MEP', path: '..\\MEP\\mep.dwg', type: 'attach', status: 'FileNotFound', references: 1 }] };
    case 'count_entities':
      return { total: d.entities, by_type: { LINE: 5400, LWPOLYLINE: 2400, INSERT: 1200, TEXT: 1200, DIMENSION: 960, ARC: 600, HATCH: 240 }, ...byLayer(d.layers, d.entities, d.layers.length) };
    case 'list_entities': {
      const limit = typeof params.limit === 'number' ? params.limit : OLD ? 200 : 50;
      const total = typeof params.total === 'number' ? params.total : Math.min(d.entities, 600);
      const n = Math.min(limit, total);
      const textOnly = params.types && JSON.stringify(params.types).includes('TEXT');
      const entities = Array.from({ length: n }, (_, i) =>
        textOnly
          ? { handle: H(i), type: 'TEXT', layer: 'A-TEXT', text: ['P. NGỦ 1', 'P. KHÁCH', 'BẾP', 'WC', 'S=12.5m²'][i % 5], height: 250, position: pt(i) }
          : i % 3 === 0
            ? { handle: H(i), type: 'LWPOLYLINE', layer: d.layers[i % d.layers.length], vertices: 4 + (i % 5), closed: i % 2 === 0, length: num(12400.512345 + i), area: OLD ? 9600123.456789 : 9600123, first: pt(i) }
            : { handle: H(i), type: 'LINE', layer: d.layers[i % d.layers.length], start: pt(i), end: pt(i + 1), length: num(3600.000123 + i * 1.234567) },
      );
      return { total, returned: n, offset: 0, entities, ...(n < total ? { note: OLD ? `Only ${n} of ${total} returned. Use offset=${n} for the next page, or narrow the filter.` : `Only ${n} of ${total} returned (${total - n} more). Use offset=${n} for the next page, a larger limit (max 2000), or narrow the filter.` } : {}) };
    }
    case 'get_entity':
      return { handle: params.handle ?? '2A0', type: 'LWPOLYLINE', layer: 'A-WALL', vertices: [[0, 0], [3600, 0], [3600, 4200], [0, 4200]], closed: true, length: 15600, area: 15120000, color: 'bylayer', linetype: 'ByLayer', lineweight: 'ByLayer' };
    case 'batch_execute': {
      const calls = Array.isArray(params.calls) ? (params.calls as unknown[]) : [];
      let k = 0;
      return { ok_count: calls.length, error_count: 0, results: calls.map((_, i) => ({ index: i, ok: true, result: { handles: [H(500 + k++)] } })), handles: calls.map((_, i) => H(500 + i)) };
    }
    case 'draw_wall':
      return { handles: Array.from({ length: 4 }, (_, i) => H(900 + i)), outlines: 2, area_m2: 15.12 };
    case 'verify_drawing':
      return { checked: 42, ok: true, issues: [], fixed: [], note: 'No issue found.' };
    case 'set_entity_props':
    case 'edit_text': {
      const hs = Array.isArray(params.handles) ? (params.handles as string[]) : [String(params.handle ?? '2A0')];
      return { modified: hs.length, handles: hs };
    }
    case 'capture_view':
      return { image_png_base64: PNG_1024, width: 1024, height: 640, window: { min: [0, 0], max: [42000, 26250] }, scale: '1 px = 41 mm' };
    default:
      return { handles: [H(700)] };
  }
}

/** A real 1024 x 640 PNG (one colour): the API bills images by size, not by bytes. */
function png(w: number, h: number): string {
  const crcTable = Array.from({ length: 256 }, (_, n) => {
    let c = n;
    for (let k = 0; k < 8; k++) c = c & 1 ? 0xedb88320 ^ (c >>> 1) : c >>> 1;
    return c >>> 0;
  });
  const crc = (b: Buffer) => {
    let c = 0xffffffff;
    for (const x of b) c = crcTable[(c ^ x) & 0xff]! ^ (c >>> 8);
    return (c ^ 0xffffffff) >>> 0;
  };
  const chunk = (type: string, data: Buffer) => {
    const len = Buffer.alloc(4);
    len.writeUInt32BE(data.length);
    const td = Buffer.concat([Buffer.from(type, 'ascii'), data]);
    const c = Buffer.alloc(4);
    c.writeUInt32BE(crc(td));
    return Buffer.concat([len, td, c]);
  };
  const ihdr = Buffer.alloc(13);
  ihdr.writeUInt32BE(w, 0);
  ihdr.writeUInt32BE(h, 4);
  ihdr[8] = 8;
  ihdr[9] = 2;
  const row = Buffer.alloc(1 + w * 3, 0xf0);
  row[0] = 0;
  const raw = Buffer.concat(Array.from({ length: h }, () => row));
  return Buffer.concat([Buffer.from([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]), chunk('IHDR', ihdr), chunk('IDAT', zlib.deflateSync(raw)), chunk('IEND', Buffer.alloc(0))]).toString('base64');
}
const PNG_1024 = png(1024, 640);

// ------------------------------------------------------------------ scenarios

export interface Call {
  tool: string;
  input: Record<string, unknown>;
}
export type Step = Call[] | { text: string };
export interface Turn {
  message: Omit<UserMessage, 'type'>;
  steps: Step[];
}
export interface Scenario {
  name: string;
  drawing: Drawing;
  turns: Turn[];
}

const cad = (tool: string, input: Record<string, unknown> = {}): Call => ({ tool: `mcp__claudecad__${tool}`, input });
const NOTES = 'Công trình: nhà phố 5 tầng, Q.7. Cao độ: tầng 1 +0.450, tầng điển hình 3.600. Tường bao 220, tường ngăn 110. Khung tên: KT-A3 góc phải dưới. Đặt tên layer theo chuẩn A-*, chữ Arial. Kích thước ghi theo trục, đơn vị mm.';
const ctx = { scale: '1:100', notes: NOTES };
const LONG = (n: number, s: string) => s.repeat(Math.ceil(n / s.length)).slice(0, n);
const VI_REPORT = 'Tớ đã vẽ xong. Tự kiểm: ✓. Phòng ngủ 3.6x4.2 m, WC 1.8x2.4 m, tường 220 trên A-WALL, cửa đi 900 mở vào phòng, kích thước theo trục trên A-DIM, tên phòng cao 350 trên A-TEXT. ';
const designLayers = ['A-AXIS', 'A-WALL', 'A-DOOR', 'A-WIND', 'A-DIM', 'A-TEXT', 'A-FURN', 'A-HATCH'];

export const SCENARIOS: Scenario[] = [
  {
    name: 'A. Vẽ mặt bằng (skill kiến trúc, hỏi thông số, tự kiểm, ảnh)',
    drawing: { layers: layerNames(12), entities: 40, blocks: 3 },
    turns: [
      {
        message: { text: 'vẽ phòng ngủ 3.6x4.2m và WC 1.8x2.4m, tường 220, 1 cửa đi 900, ghi kích thước và tên phòng', drawing: 'du-an.dwg', skills: ['ve-kien-truc'], context: ctx },
        steps: [
          [{ tool: 'Skill', input: { skill: 'claudecad-skills:ve-kien-truc' } }],
          [cad('get_drawing_info'), cad('list_layers')],
          { text: LONG(700, 'Trước khi vẽ, cậu xác nhận giúp tớ các thông số: 1. Tỷ lệ in 1:100; 2. Tường 220 / 110; 3. Cửa đi 900 mở vào trong; 4. Layer A-*; 5. Chữ tên phòng 3.5 mm. ') },
        ],
      },
      {
        message: { text: 'ok, vẽ theo mẫu', drawing: 'du-an.dwg', skills: ['ve-kien-truc'], context: ctx },
        steps: [
          [{ tool: 'ToolSearch', input: { query: 'select:mcp__claudecad__draw_wall,mcp__claudecad__create_text_style,mcp__claudecad__create_dim_style,mcp__claudecad__set_current_styles' } }],
          [cad('batch_execute', { calls: [...designLayers.map((n, i) => ({ tool: 'create_layer', params: { name: n, color: i + 1, linetype: 'CONTINUOUS', lineweight: 0.25 } })), { tool: 'create_text_style', params: { name: 'KT-ARIAL', font: 'Arial', width_factor: 0.85 } }, { tool: 'create_dim_style', params: { name: 'KT-100', scale: 100, text_height: 2.5, arrow: 'archtick' } }] })],
          [cad('draw_wall', { paths: [{ points: [[0, 0], [3600, 0], [3600, 4200], [0, 4200]], closed: true }, { points: [[3600, 0], [5400, 0], [5400, 2400], [3600, 2400]], closed: true }], thickness: 220, layer: 'A-WALL' })],
          [cad('batch_execute', { calls: [{ tool: 'draw_line', params: { start: { snap: 'end', of: '384' }, end: [1800, 900], layer: 'A-DOOR' } }, { tool: 'draw_arc', params: { center: [900, 0], radius: 900, start_angle: 0, end_angle: 90, layer: 'A-DOOR' } }, ...['P. NGỦ', 'WC'].map((t, i) => ({ tool: 'add_text', params: { text: t, position: [1800 + i * 2700, 2100], height: 350, layer: 'A-TEXT' } })), ...Array.from({ length: 6 }, (_, i) => ({ tool: 'add_dim_linear', params: { p1: [i * 900, 0], p2: [i * 900 + 900, 0], position: [i * 900, -800], layer: 'A-DIM' } }))] })],
          [cad('verify_drawing', { expect: { 'A-WALL': 4, 'A-DOOR': 2, 'A-TEXT': 2, 'A-DIM': 6 } })],
          [cad('capture_view', {})],
          [cad('suggest_next_steps', { items: ['Ghi diện tích các phòng', 'Thêm cửa sổ cho phòng ngủ'] })],
          { text: VI_REPORT },
        ],
      },
    ],
  },
  {
    name: 'B. Rà soát file nhiều layer (skill kiểm tra cấu trúc, 150 layer, 12 000 đối tượng)',
    drawing: { layers: layerNames(150), entities: 12000, blocks: 80 },
    turns: [
      {
        message: { text: 'kiểm tra cấu trúc bản vẽ này giúp tớ, có gì bất thường không', drawing: 'du-an.dwg', skills: ['kiem-tra-cau-truc-ban-ve'], context: ctx },
        steps: [
          [{ tool: 'Skill', input: { skill: 'claudecad-skills:kiem-tra-cau-truc-ban-ve' } }],
          [cad('get_drawing_info'), cad('list_layers')],
          [{ tool: 'ToolSearch', input: { query: 'select:mcp__claudecad__list_block_defs,mcp__claudecad__list_styles,mcp__claudecad__list_layouts,mcp__claudecad__list_xrefs,mcp__claudecad__count_entities' } }],
          [cad('list_block_defs'), cad('list_styles'), cad('list_layouts'), cad('list_xrefs')],
          [cad('count_entities')],
          [cad('list_entities', OLD ? { layers: ['0'], limit: 200, total: 340 } : { layers: ['0'], total: 340 })],
          { text: LONG(2600, 'Kết quả rà soát: 150 layer, 37 layer xref KC, 12 layer trống; 340 đối tượng trên layer 0 (nên chuyển); 1 xref MEP không tìm thấy file; 80 block, 14 block không dùng; 3 text style trùng font. ') },
        ],
      },
    ],
  },
  {
    name: 'C. Sửa hàng loạt (180 chữ, có thẻ xác nhận)',
    drawing: { layers: layerNames(30), entities: 2500, blocks: 20 },
    turns: [
      {
        message: { text: 'đổi tất cả chữ cao 250 trên layer A-TEXT thành cao 350 và chuyển sang layer A-ANNO', drawing: 'du-an.dwg', context: ctx },
        steps: [
          [cad('list_entities', { layers: ['A-TEXT'], types: ['TEXT'], limit: 200, total: 180 })],
          [cad('request_confirmation', { text: 'Đổi 180 chữ trên A-TEXT: cao 350, chuyển sang A-ANNO?', count: 180, handles: Array.from({ length: 180 }, (_, i) => H(i)) })],
          { text: 'Tớ đã hiện thẻ xác nhận cho 180 chữ, cậu bấm Đồng ý để tớ làm.' },
        ],
      },
      {
        message: { text: 'Đồng ý', drawing: 'du-an.dwg', context: ctx, confirm: 'yes' },
        steps: [
          [{ tool: 'ToolSearch', input: { query: 'select:mcp__claudecad__edit_text' } }],
          // T5 (docs/ke-hoach-giam-token-dot-4.md): one edit_text with handles instead of a batch of 180 edit_text calls
          [cad('edit_text', { handles: Array.from({ length: 180 }, (_, i) => H(i)), height: 350 })],
          [cad('set_entity_props', { handles: Array.from({ length: 180 }, (_, i) => H(i)), layer: 'A-ANNO' })],
          [cad('verify_drawing', {})],
          { text: 'Xong: 180 chữ đã cao 350 và nằm trên A-ANNO. Tự kiểm: ✓.' },
        ],
      },
    ],
  },
  {
    name: 'D. Chat dài 12 lượt (mỗi lượt vẽ thêm một chút)',
    drawing: { layers: layerNames(12), entities: 60, blocks: 3 },
    turns: Array.from({ length: 12 }, (_, t) => ({
      message: { text: `vẽ thêm hình chữ nhật ${2000 + t * 100}x1500 cách hình trước 1000 về bên phải, ghi kích thước`, drawing: 'du-an.dwg', context: ctx },
      steps: [
        [cad('batch_execute', { calls: [{ tool: 'draw_rectangle', params: { corner1: [t * 3000, 0], corner2: [t * 3000 + 2000 + t * 100, 1500], layer: 'A-WALL' } }, { tool: 'add_dim_linear', params: { p1: [t * 3000, 0], p2: [t * 3000 + 2000, 0], position: [t * 3000, -600], layer: 'A-DIM' } }] })],
        [cad('verify_drawing', {})],
        [cad('suggest_next_steps', { items: ['Vẽ thêm một hình nữa', 'Ghi diện tích'] })],
        { text: `Đã vẽ hình thứ ${t + 1} và ghi kích thước. Tự kiểm: ✓.` },
      ],
    })),
  },
];

// ------------------------------------------------------------------ fake streaming API driven by the script

interface Recorded {
  scenario: number;
  turn: number;
  step: number;
  /** Order of arrival among all requests (main and side). */
  seq: number;
  body: Record<string, unknown>;
}

class ScriptedApi {
  recorded: Recorded[] = [];
  side = 0;
  sideBodies: Recorded[] = [];
  private scenario = 0;
  private turn = 0;
  private steps: Step[] = [];
  private next = 0;
  private pendingIds = new Set<string>();
  private marker = '';
  private seq = 0;
  private arrival = 0;

  startTurn(scenario: number, turn: number, steps: Step[], marker: string): void {
    this.scenario = scenario;
    this.turn = turn;
    this.steps = steps;
    this.next = 0;
    this.pendingIds = new Set();
    this.marker = marker;
  }

  /** Main-loop request of the current turn: it carries the user's words or the results of our last calls. */
  private isMain(b: Record<string, unknown>): boolean {
    // everything after Claude's last answer: the user's message (the CLI may add a system message after it)
    const msgs = (b.messages as Array<{ role: string; content: unknown }>) ?? [];
    let i = msgs.length;
    while (i > 0 && msgs[i - 1]!.role !== 'assistant') i--;
    if (i === msgs.length) return false;
    const s = JSON.stringify(msgs.slice(i).map((m) => m.content));
    if (this.next === 0) return s.includes(this.marker);
    return [...this.pendingIds].some((id) => s.includes(id));
  }

  handle(body: string, res: http.ServerResponse): void {
    let b: Record<string, unknown> = {};
    try {
      b = JSON.parse(body) as Record<string, unknown>;
    } catch {
      res.writeHead(404);
      res.end('{}');
      return;
    }
    const tools = (b.tools as unknown[]) ?? [];
    const seq = ++this.arrival;
    if (!b.messages || tools.length === 0 || !this.isMain(b) || this.next >= this.steps.length) {
      this.side++;
      this.sideBodies.push({ scenario: this.scenario, turn: this.turn, step: -1, seq, body: b });
      return this.reply(res, b, [{ type: 'text', text: 'ok' }], 'end_turn');
    }
    this.recorded.push({ scenario: this.scenario, turn: this.turn, step: this.next, seq, body: b });
    const step = this.steps[this.next++]!;
    if ('text' in step) return this.reply(res, b, [{ type: 'text', text: step.text }], 'end_turn');
    this.pendingIds = new Set();
    const blocks = step.map((c) => {
      const id = `toolu_m${this.scenario}_${this.turn}_${++this.seq}`;
      this.pendingIds.add(id);
      return { type: 'tool_use', id, name: c.tool, input: c.input };
    });
    this.reply(res, b, blocks, 'tool_use');
  }

  private reply(res: http.ServerResponse, b: Record<string, unknown>, blocks: Array<Record<string, unknown>>, stop: string): void {
    const ev: Array<Record<string, unknown>> = [
      { type: 'message_start', message: { id: `msg_${++this.seq}`, type: 'message', role: 'assistant', model: b.model ?? 'claude-opus-5-5', content: [], stop_reason: null, stop_sequence: null, usage: { input_tokens: 10, output_tokens: 1 } } },
    ];
    blocks.forEach((blk, i) => {
      if (blk.type === 'text') {
        ev.push({ type: 'content_block_start', index: i, content_block: { type: 'text', text: '' } });
        ev.push({ type: 'content_block_delta', index: i, delta: { type: 'text_delta', text: blk.text } });
      } else {
        ev.push({ type: 'content_block_start', index: i, content_block: { type: 'tool_use', id: blk.id, name: blk.name, input: {} } });
        ev.push({ type: 'content_block_delta', index: i, delta: { type: 'input_json_delta', partial_json: JSON.stringify(blk.input) } });
      }
      ev.push({ type: 'content_block_stop', index: i });
    });
    ev.push({ type: 'message_delta', delta: { stop_reason: stop, stop_sequence: null }, usage: { output_tokens: 20 } });
    ev.push({ type: 'message_stop' });
    if (b.stream === false) {
      res.writeHead(200, { 'content-type': 'application/json' });
      res.end(JSON.stringify({ id: 'm', type: 'message', role: 'assistant', model: b.model, content: blocks, stop_reason: stop, usage: { input_tokens: 1, output_tokens: 1 } }));
      return;
    }
    res.writeHead(200, { 'content-type': 'text/event-stream' });
    for (const e of ev) res.write(`event: ${e.type}\ndata: ${JSON.stringify(e)}\n\n`);
    res.end();
  }
}

// ------------------------------------------------------------------ analysis

type Cat = 'cố định: tool' | 'cố định: system prompt' | 'nhắc của SDK (tên tool hoãn nạp, skill…)' | 'tin người dùng + preamble' | 'skill nạp vào' | 'schema tool nạp thêm' | 'kết quả tool (chữ)' | 'ảnh' | 'Claude gọi tool (input)' | 'Claude viết chữ';
const CATS: Cat[] = ['cố định: tool', 'cố định: system prompt', 'nhắc của SDK (tên tool hoãn nạp, skill…)', 'tin người dùng + preamble', 'skill nạp vào', 'schema tool nạp thêm', 'kết quả tool (chữ)', 'ảnh', 'Claude gọi tool (input)', 'Claude viết chữ'];

interface Block {
  type: string;
  text?: string;
  id?: string;
  name?: string;
  input?: unknown;
  tool_use_id?: string;
  content?: unknown;
  tool_name?: string;
  source?: { data?: string };
}

/** Tokens per category in one request body; tool results also per tool. */
function breakdown(body: Record<string, unknown>): { cats: Record<Cat, number>; byTool: Record<string, number> } {
  const cats = Object.fromEntries(CATS.map((c) => [c, 0])) as Record<Cat, number>;
  const byTool: Record<string, number> = {};
  const tools = (body.tools as Array<Record<string, unknown>>) ?? [];
  cats['cố định: tool'] = countTokens(JSON.stringify(tools.filter((t) => !t.defer_loading)));
  const toolDef = new Map(tools.map((t) => [String(t.name), t]));
  const system = Array.isArray(body.system) ? (body.system as Array<{ text: string }>).map((s) => s.text).join('\n') : String(body.system ?? '');
  cats['cố định: system prompt'] = countTokens(system);
  const names = new Map<string, string>();
  for (const m of (body.messages as Array<{ role: string; content: unknown }>) ?? []) {
    const blocks: Block[] = typeof m.content === 'string' ? [{ type: 'text', text: m.content }] : (m.content as Block[]);
    for (const blk of blocks) {
      if (blk.type === 'text') {
        const t = blk.text ?? '';
        if (m.role === 'assistant') cats['Claude viết chữ'] += countTokens(t);
        else if (t.startsWith('Base directory for this skill')) cats['skill nạp vào'] += countTokens(t);
        else if (t.includes('<system-reminder>') || m.role === 'system') cats['nhắc của SDK (tên tool hoãn nạp, skill…)'] += countTokens(t);
        else cats['tin người dùng + preamble'] += countTokens(t);
      } else if (blk.type === 'tool_use') {
        names.set(blk.id!, blk.name!);
        cats['Claude gọi tool (input)'] += countTokens(JSON.stringify(blk.input));
      } else if (blk.type === 'tool_result') {
        const tool = names.get(blk.tool_use_id!) ?? '?';
        const parts: Block[] = typeof blk.content === 'string' ? [{ type: 'text', text: blk.content }] : ((blk.content as Block[]) ?? []);
        for (const p of parts) {
          if (p.type === 'image') cats['ảnh'] += Math.round((1024 * 640) / 750);
          else if (p.type === 'tool_reference') cats['schema tool nạp thêm'] += countTokens(JSON.stringify(toolDef.get(String(p.tool_name)) ?? {}));
          else {
            const n = countTokens(p.text ?? JSON.stringify(p));
            if (tool === 'Skill' || tool === 'Read') cats['skill nạp vào'] += n;
            else if (tool === 'ToolSearch') cats['schema tool nạp thêm'] += n;
            else {
              cats['kết quả tool (chữ)'] += n;
              const short = tool.replace('mcp__claudecad__', '');
              byTool[short] = (byTool[short] ?? 0) + n;
            }
          }
        }
      } else if (blk.type === 'image') cats['ảnh'] += Math.round((1024 * 640) / 750);
      else if (m.role === 'user') cats['nhắc của SDK (tên tool hoãn nạp, skill…)'] += countTokens(JSON.stringify(blk));
    }
  }
  return { cats, byTool };
}

const sum = (r: Record<string, number>) => Object.values(r).reduce((a, b) => a + b, 0);

interface ScenarioReport {
  name: string;
  requests: number;
  sideRequests: number;
  perTurn: Array<{ turn: number; requests: number; lastInput: number; costInput: number; costOutput: number }>;
  lastRequest: Record<Cat, number>;
  costByCat: Record<Cat, number>;
  inputTotalNoCache: number;
  costWithCache: number;
  costNoCache: number;
  outputTokens: number;
  byTool: Record<string, number>;
  autoCompactThreshold?: number;
  contextTokens?: number;
  /** Requests the SDK makes by itself: next-prompt suggestion after each turn, session title. */
  side: Record<string, { n: number; tokens: number; cost: number }>;
}

/**
 * The SDK's own requests. The suggestion repeats the conversation of the turn's last request (read from the cache)
 * plus its instruction (written); the title request is small and has no prefix in the cache.
 */
/** Tokens of what a side request shares with a main request (tools, system and the common first messages). */
function sharedTokens(side: Record<string, unknown>, main: Record<string, unknown>): number {
  // cache breakpoints sit at different places in the two requests: compare the content only
  const j = (v: unknown) => JSON.stringify(v, (k, x: unknown) => (k === 'cache_control' ? undefined : x));
  const live = (t: unknown) => ((t as Array<{ defer_loading?: boolean }>) ?? []).filter((x) => !x.defer_loading);
  if (j(live(side.tools)) !== j(live(main.tools)) || j(side.system) !== j(main.system)) return 0;
  const a = (side.messages as unknown[]) ?? [];
  const b = (main.messages as unknown[]) ?? [];
  let k = 0;
  while (k < Math.min(a.length, b.length) && j(a[k]) === j(b[k])) k++;
  return sum(breakdown({ ...side, messages: a.slice(0, k) }).cats);
}

function sideCosts(main: Recorded[], sides: Recorded[]): Record<string, { n: number; tokens: number; cost: number }> {
  const out: Record<string, { n: number; tokens: number; cost: number }> = {};
  for (const sd of sides) {
    const total = sum(breakdown(sd.body).cats);
    const hasTools = ((sd.body.tools as unknown[]) ?? []).length > 0;
    const kind = hasTools ? 'gợi ý câu tiếp theo (SDK, promptSuggestions)' : 'đặt tên phiên (SDK)';
    let cost: number;
    if (hasTools) {
      const carried = Math.min(total, Math.max(0, ...main.filter((m) => m.seq < sd.seq).map((m) => sharedTokens(sd.body, m.body))));
      cost = carried * PRICE.read + (total - carried) * PRICE.write + 20 * PRICE.output;
    } else {
      const cached = JSON.stringify(sd.body).includes('cache_control');
      cost = total * (cached ? PRICE.write : 1) + 15 * PRICE.output;
    }
    const k = (out[kind] ??= { n: 0, tokens: 0, cost: 0 });
    k.n++;
    k.tokens += total;
    k.cost += cost;
  }
  return out;
}

function analyse(name: string, recs: Recorded[], sides: Recorded[], allMain: Recorded[]): ScenarioReport {
  const side = sides.length;
  const rows = recs.map((r) => ({ turn: r.turn, ...breakdown(r.body) }));
  if (rows.length === 0) throw new Error(`${name}: no request of the script was recorded`);
  const costByCat = Object.fromEntries(CATS.map((c) => [c, 0])) as Record<Cat, number>;
  let prev: Record<Cat, number> | null = null;
  let inputTotalNoCache = 0;
  let outputTokens = 0;
  const perTurn = new Map<number, { turn: number; requests: number; lastInput: number; costInput: number; costOutput: number }>();
  rows.forEach((row, i) => {
    const t = perTurn.get(row.turn) ?? { turn: row.turn + 1, requests: 0, lastInput: 0, costInput: 0, costOutput: 0 };
    t.requests++;
    t.lastInput = sum(row.cats);
    inputTotalNoCache += sum(row.cats);
    for (const c of CATS) {
      // what the previous request already sent is read from the cache; what is new is written once
      const carried = prev ? Math.min(prev[c], row.cats[c]) : 0;
      const fresh = row.cats[c] - carried;
      const cost = carried * PRICE.read + fresh * PRICE.write;
      costByCat[c] += cost;
      t.costInput += cost;
    }
    // Claude's output of this request = what the next request carries more in the assistant categories
    const next = rows[i + 1];
    const out = next && next.turn === row.turn ? Math.max(0, next.cats['Claude gọi tool (input)'] + next.cats['Claude viết chữ'] - row.cats['Claude gọi tool (input)'] - row.cats['Claude viết chữ']) : 60;
    outputTokens += out;
    t.costOutput += out * PRICE.output;
    perTurn.set(row.turn, t);
    prev = row.cats;
  });
  const byTool: Record<string, number> = {};
  const last = rows[rows.length - 1]!;
  for (const [k, v] of Object.entries(last.byTool)) byTool[k] = v;
  const costWithCache = sum(costByCat) + outputTokens * PRICE.output;
  return {
    name, requests: rows.length, sideRequests: side, perTurn: [...perTurn.values()], lastRequest: last.cats, costByCat,
    inputTotalNoCache, costWithCache, costNoCache: inputTotalNoCache + outputTokens * PRICE.output, outputTokens, byTool,
    side: sideCosts(allMain, sides),
  };
}

// ------------------------------------------------------------------ run

/** The CLI must see a plain machine, not the environment this script runs in (another Claude session, CI…). */
function cleanEnv(): void {
  for (const k of Object.keys(process.env)) if (/^(CLAUDE|CCR_|ANTHROPIC_|OTEL_)/i.test(k)) delete process.env[k];
  process.env.HOME = fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-home-'));
  // a variant: MEASURE_AUTOCOMPACT_PCT=10 → what the CLI reports with CLAUDE_AUTOCOMPACT_PCT_OVERRIDE=10
  const pct = process.env.MEASURE_AUTOCOMPACT_PCT;
  if (pct) process.env.CLAUDE_AUTOCOMPACT_PCT_OVERRIDE = pct;
}

export async function main(): Promise<void> {
  await loadTokenizer();
  cleanEnv();
  const outDir = process.argv[2] ?? fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-turns-'));
  fs.mkdirSync(outDir, { recursive: true });
  const api = new ScriptedApi();
  const server = http.createServer((req, res) => {
    let body = '';
    req.on('data', (c: Buffer) => (body += c.toString('utf8')));
    req.on('end', () => {
      if (req.url?.includes('count_tokens')) {
        res.writeHead(200, { 'content-type': 'application/json' });
        res.end(JSON.stringify({ input_tokens: Math.round(body.length / 3.66) }));
        return;
      }
      api.handle(body, res);
    });
  });
  await new Promise<void>((r) => server.listen(0, '127.0.0.1', r));
  process.env.ANTHROPIC_BASE_URL = `http://127.0.0.1:${(server.address() as AddressInfo).port}`;
  process.env.ANTHROPIC_API_KEY = 'sk-ant-measure';
  process.env.NO_PROXY = process.env.no_proxy = '127.0.0.1,localhost';
  const here = path.dirname(fileURLToPath(import.meta.url));
  const reports: ScenarioReport[] = [];

  for (let s = 0; s < SCENARIOS.length; s++) {
    if (process.env.MEASURE_ONLY && !process.env.MEASURE_ONLY.split(',').includes(String(s))) continue; // e.g. MEASURE_ONLY=3
    const sc = SCENARIOS[s]!;
    let done: () => void = () => {};
    const session = new AgentSession({
      emit: (m) => {
        if (m.type === 'turn_end') done();
      },
      bridge: {
        call: async (tool, params): Promise<ToolResponse> => ({ id: 'm', ok: true, result: fakeResult(tool, params as Record<string, unknown>, sc.drawing) }),
        status: () => {},
      },
      version: 'measure',
      workDir: fs.mkdtempSync(path.join(os.tmpdir(), 'claudecad-turns-')),
      skillsDir: path.resolve(here, '..', '..', '..', 'skills'),
      model: process.env.CLAUDECAD_MODEL || 'claude-opus-5-5',
      fallbackModel: process.env.CLAUDECAD_FALLBACK_MODEL || 'claude-sonnet-5-5',
      log: () => {},
    });
    const first = api.recorded.length;
    for (let t = 0; t < sc.turns.length; t++) {
      const turn = sc.turns[t]!;
      const marker = `#${s}.${t}`;
      api.startTurn(s, t, turn.steps, marker);
      const ended = new Promise<void>((r) => (done = r));
      session.sendMessage({ type: 'user_message', ...turn.message, text: `${turn.message.text} ${marker}` });
      await Promise.race([ended, new Promise((r) => setTimeout(r, 120_000))]);
      await new Promise((r) => setTimeout(r, 1500)); // let the SDK's own requests of this turn arrive first
    }
    await new Promise((r) => setTimeout(r, 3000)); // the last turn's suggestion request
    const report = analyse(sc.name, api.recorded.slice(first), api.sideBodies.filter((r) => r.scenario === s), api.recorded);
    try {
      const q = (session as unknown as { q?: Query }).q;
      const usage = q ? await q.getContextUsage({ detail: 'summary' }) : undefined;
      if (usage) {
        report.autoCompactThreshold = usage.autoCompactThreshold;
        report.contextTokens = (usage as { totalTokens?: number }).totalTokens;
      }
    } catch {
      // older CLI: no context usage
    }
    session.close();
    reports.push(report);
    fs.writeFileSync(path.join(outDir, `scenario-${s}.json`), JSON.stringify(api.recorded.slice(first).map((r) => r.body), null, 0));
    fs.writeFileSync(path.join(outDir, `scenario-${s}-side.json`), JSON.stringify(api.sideBodies.filter((r) => r.scenario === s).map((r) => r.body), null, 0));
  }
  server.close();

  console.log(`Tokens: ${tokenizerName}. Prices relative to one uncached input token: cache read ${PRICE.read}, write ${PRICE.write}, output ${PRICE.output}.`);
  for (const r of reports) {
    console.log(`\n## ${r.name}`);
    console.log(`requests: ${r.requests} (+${r.sideRequests} side requests)${r.autoCompactThreshold ? `, auto-compact at ${r.autoCompactThreshold} tokens` : ''}`);
    console.log('turn\trequests\tinput of its last request\tcost input (cache)\tcost output');
    for (const t of r.perTurn) console.log(`${t.turn}\t${t.requests}\t${t.lastInput}\t${Math.round(t.costInput)}\t${Math.round(t.costOutput)}`);
    console.log('category\tin the last request\tcost with cache (input)');
    for (const c of CATS) console.log(`${c}\t${r.lastRequest[c]}\t${Math.round(r.costByCat[c])}`);
    console.log(`TOTAL\t${sum(r.lastRequest)}\t${Math.round(sum(r.costByCat))}`);
    console.log(`tool results in the last request by tool: ${Object.entries(r.byTool).sort((a, b) => b[1] - a[1]).map(([k, v]) => `${k} ${v}`).join(', ')}`);
    for (const [k, v] of Object.entries(r.side)) console.log(`side: ${k}: ${v.n} requests, ${v.tokens} tokens sent, cost ${Math.round(v.cost)}`);
    const sideCost = Object.values(r.side).reduce((a, v) => a + v.cost, 0);
    console.log(`scenario cost (token-equivalents): with cache ${Math.round(r.costWithCache + sideCost)} = main input ${Math.round(sum(r.costByCat))} + main output ${r.outputTokens} x ${PRICE.output} + SDK side requests ${Math.round(sideCost)}; main requests without any cache ${Math.round(r.costNoCache)}`);
  }
  fs.writeFileSync(path.join(outDir, 'report.json'), JSON.stringify(reports, null, 2));
  console.log(`\nRequests and report: ${outDir}`);
}

const isMain = process.argv[1] && path.resolve(process.argv[1]) === fileURLToPath(import.meta.url);
if (isMain) {
  main().then(
    () => process.exit(0),
    (e: unknown) => {
      console.error(e);
      process.exit(1);
    },
  );
}
