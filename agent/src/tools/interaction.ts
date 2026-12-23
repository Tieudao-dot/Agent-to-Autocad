import { tool } from '@anthropic-ai/claude-agent-sdk';
import { z } from 'zod';
import type { SidecarToPlugin } from '../ipc/protocol.js';
import { CONFIRM_THRESHOLD } from '../agent/confirmation.js';
import { leavesDrawing, OUTPUT_TOOLS, type AutoDecide } from '../agent/autoDecide.js';
import { handles, type AnyTool } from './common.js';

/** Tools answered by the sidecar itself (not forwarded to the plugin). */
export const LOCAL_TOOL_NAMES = ['request_confirmation', 'ask_user', 'propose_plan', 'report_progress', 'suggest_next_steps', 'propose_skill', 'record_decision'];

export const SKILL_NAME_RX = /^[a-z0-9][a-z0-9-]{0,63}$/;

let seq = 0;

/** The SKILL.md text of a drafted skill (frontmatter + body). */
export function skillMarkdown(name: string, description: string, body: string): string {
  // quoted: a ": " or " #" in a Vietnamese description must not break the YAML frontmatter
  const desc = JSON.stringify(description.replace(/\r?\n/g, ' ').replace(/"/g, "'").trim());
  const text = body.replace(/\r\n/g, '\n').trim();
  // Claude sometimes repeats the frontmatter in the body: keep only ours
  const withoutFrontmatter = text.startsWith('---') ? text.replace(/^---\n[\s\S]*?\n---\n?/, '').trim() : text;
  return `---\nname: ${name}\ndescription: ${desc}\n---\n\n${withoutFrontmatter}\n`;
}

const textResult = (text: string) => ({ content: [{ type: 'text' as const, text }] });

/** Palette-side tools: confirmation card, plan card, next-step buttons, skill draft card. */
export function interactionTools(emit: (msg: SidecarToPlugin) => void, auto?: AutoDecide): AnyTool[] {
  return [
    tool(
      'request_confirmation',
      'Show a confirmation card with "Đồng ý" / "Hủy" buttons (and "Xem trước" to highlight the objects) BEFORE any destructive operation that ' +
        'needs confirmation (erase by filter, changing more than 20 objects, deleting layouts/xrefs). text: one short Vietnamese sentence ' +
        'with the count and what will happen, e.g. "Xóa 57 đối tượng trên layer A-TEMP?". handles: the affected objects (for the preview). ' +
        'After calling it, END YOUR TURN without further tool calls; the answer arrives as the next user message.',
      {
        text: z.string().min(1),
        count: z.number().int().min(0).optional(),
        handles: handles.max(5000).optional(),
        tool: z.enum(OUTPUT_TOOLS).optional().describe('Only when asking to print / save: the tool to run after the yes.'),
      },
      async (args) => {
        const output = args.tool ?? (auto?.on ? auto.refused : undefined);
        if (auto?.on && !output && !leavesDrawing(args.text)) {
          // more than 20 objects: counted and reported by the gate itself once they really changed
          if ((args.handles?.length ?? 0) <= CONFIRM_THRESHOLD) {
            emit({ type: 'auto_decision', key: auto.nextKey(), problem: args.text, choice: 'Làm luôn, không hỏi', basis: 'auto' });
          }
          return textResult('"Tự động làm" is on: no card is shown and this is already in the report. Go on and do it now, in this turn.');
        }
        const id = `confirm-${++seq}`;
        emit({ type: 'confirm_request', id, text: args.text, ...(args.count !== undefined ? { count: args.count } : {}), ...(args.handles ? { handles: args.handles } : {}), ...(output ? { tool: output } : {}) });
        return textResult('The confirmation card is shown to the user. End your turn now; their answer comes in the next message.');
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,

    tool(
      'ask_user',
      'Ask the user what you need to know before you can go on: a popup shows the questions one at a time. Only for major and critical points ' +
        '(main sizes nothing tells you, two really different meanings, a skill that says to ask first, two clauses that contradict each other); put ALL ' +
        'questions of the task in one call. Small and medium points: decide yourself (record_decision). Never write a question in your reply instead. options: 2-4 short answers with real values, the one you recommend first (do not write "đề xuất" ' +
        'yourself; the user can always type another answer). why: one short reason. handles: objects the question is about. All in Vietnamese. ' +
        'context: optional short Markdown explanation shown above the questions (a comparison table, the two clauses quoted, a list) when the user needs it to decide. ' +
        'Not for destructive operations (request_confirmation), plans (propose_plan), requests against a project rule (confirm_rule_deviation), ' +
        'or polite closing questions. After calling it, END YOUR TURN; the answers arrive as the next user message.',
      {
        questions: z.array(z.object({
          question: z.string().min(1).max(500),
          why: z.string().max(300).optional(),
          level: z.enum(['medium', 'major', 'critical']).optional(),
          options: z.array(z.object({ label: z.string().min(1).max(120), detail: z.string().max(200).optional() })).max(4).optional(),
          handles: handles.max(5000).optional(),
        })).min(1).max(8),
        context: z.string().max(6000).optional(),
      },
      async (args) => {
        if (auto?.on) {
          auto.questionSkipped(args.questions.length);
          return textResult(
            '"Tự động làm" is on: the user is not asked. Decide each question yourself now (project rules > base drawing > chat and approved plan > skill > ' +
              'common practice and the drawing), call record_decision for each, and go on in this turn.',
          );
        }
        // FB-26: points Claude itself calls medium are not worth a stop, unless the user chose "Hỏi kỹ"
        const shown = args.questions.filter((x) => auto === undefined || auto.careful || x.level !== 'medium');
        const own = args.questions.length - shown.length;
        if (own > 0) auto?.questionSkipped(own);
        if (shown.length === 0) {
          return textResult('Medium points are not asked: decide each one yourself now (rules > base drawing > chat and plan > skill > common practice), call record_decision for each, and go on in this turn.');
        }
        const id = `ask-${++seq}`;
        emit({ type: 'ask_request', id, questions: shown.map(({ level: _level, ...x }) => x), ...(args.context?.trim() ? { context: args.context.trim() } : {}) });
        return textResult(
          (own > 0 ? `${own} medium question(s) were left out: decide those yourself and call record_decision for each. ` : '') +
            'The questions are shown to the user in a popup. End your turn now without repeating them; the answers come in the next message.',
        );
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,

    tool(
      'propose_plan',
      'Show a plan card with "Làm" / "Sửa kế hoạch" / "Bỏ" buttons BEFORE a big multi-step drawing task (a whole floor plan, a full MEP layout, ' +
        'many sheets, roughly more than 50 new objects or several different drawing steps). summary: one Vietnamese sentence; steps: 2-12 short ' +
        'Vietnamese steps with the key sizes, layers and assumptions. Look at the drawing first (get_drawing_info, list_layers) but do not change it. ' +
        'After calling it, END YOUR TURN; "Làm" arrives as the next user message ("Làm theo kế hoạch."), or the user writes what to change. ' +
        'Not for small or clearly specified requests.',
      {
        summary: z.string().min(1).max(300),
        steps: z.array(z.string().min(1).max(300)).min(1).max(15),
      },
      async (args) => {
        const id = `plan-${++seq}`;
        emit({ type: 'plan_request', id, summary: args.summary, steps: args.steps });
        return textResult('The plan card is shown to the user. End your turn now without changing the drawing; the answer comes in the next message.');
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,

    tool(
      'report_progress',
      'Tell the palette which step of a multi-step task you are starting, so the user sees "Bước 3/7: Vẽ tường" with ✓ / ● / ○. ' +
        'While carrying out an approved plan ("Làm theo kế hoạch."): call it with step = the plan step (1-based) right BEFORE you start that ' +
        'step; the steps are the ones of your propose_plan card, do not repeat them. For a big task without a plan card (plan cards turned off), ' +
        'call it once at the start with steps = 2-12 short Vietnamese steps and step = 1, then with step only. note: optional short detail of ' +
        'the current step, e.g. "46 đoạn LINE". It does not touch the drawing and works in read-only mode. Not for small tasks.',
      {
        step: z.number().int().min(1).max(15),
        steps: z.array(z.string().min(1).max(120)).min(2).max(15).optional(),
        note: z.string().max(120).optional(),
      },
      async (args) => {
        const steps = args.steps?.map((x) => x.trim()).filter(Boolean);
        const step = steps && steps.length > 0 ? Math.min(args.step, steps.length) : args.step;
        emit({ type: 'progress', step, ...(steps && steps.length > 0 ? { steps } : {}), ...(args.note?.trim() ? { note: args.note.trim() } : {}) });
        return textResult('ok');
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,

    tool(
      'suggest_next_steps',
      'Show 1-3 buttons under your reply with the most useful NEXT requests the user is likely to make (Vietnamese, imperative, under 60 ' +
        'characters, complete enough to send as-is), e.g. "Ghi kích thước các phòng", "Thêm tên phòng và diện tích", "Bố trí đèn trần". ' +
        'Call it once, as the last tool call of a turn that changed or analysed the drawing. Do not mention the buttons in your text.',
      {
        items: z.array(z.string().min(2).max(80)).min(1).max(3),
      },
      async (args) => {
        emit({ type: 'suggestions', items: args.items, source: 'tool' });
        return textResult('ok');
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,

    tool(
      'propose_skill',
      'Draft a ClaudeCAD skill (SKILL.md) for the user to review and add with one click — only when the user asks to create a skill / ' +
        'save their standard ("tạo skill", "lưu thành chuẩn"). name: lowercase-hyphen slug (e.g. "chuan-cong-ty-x"); description: when to use ' +
        'it with trigger keywords (Vietnamese, 20-1024 characters); body: Markdown instructions — layer table (name, color, linetype, lineweight), ' +
        'text heights per scale, dimension style, symbols, step-by-step procedure — using the exact values from the conversation. ' +
        'Do not draw anything in the same turn.',
      {
        name: z.string().regex(SKILL_NAME_RX, 'lowercase letters, digits and hyphens'),
        description: z.string().min(20).max(1024),
        body: z.string().min(40).max(60_000),
      },
      async (args) => {
        emit({ type: 'skill_draft', name: args.name, description: args.description, content: skillMarkdown(args.name, args.description, args.body) });
        return textResult('The draft is shown to the user with "Xem / sửa" and "Thêm vào plugin" buttons. Tell them briefly what the skill contains and end your turn.');
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,

    tool(
      'record_decision',
      'Report one medium point you decided yourself instead of asking the user (with "Tự động làm" on: any point you would have asked about); it is listed in the final report. Not for small points. All text in short Vietnamese. basis: rule / base / ' +
        'request / skill, with source = where it says so (rule set + clause, skill name); assumption = nothing says it, you followed common practice.',
      {
        problem: z.string().min(1).max(200).describe('e.g. "Chưa có bề rộng cửa WC"'),
        choice: z.string().min(1).max(200).describe('e.g. "Cửa 700 × 2200"'),
        basis: z.enum(['rule', 'base', 'request', 'skill', 'assumption']),
        source: z.string().max(200).optional(),
        handles: handles.max(500).optional(),
      },
      async (args) => {
        if (!auto) return textResult('ok');
        if (auto.careful) return textResult('The user chose "Hỏi kỹ": ask this with ask_user instead of deciding it.');
        auto.recorded();
        emit({
          type: 'auto_decision', key: auto.nextKey(), problem: args.problem, choice: args.choice, basis: args.basis,
          ...(args.source?.trim() ? { source: args.source.trim() } : {}), ...(args.handles?.length ? { handles: args.handles } : {}),
        });
        return textResult('ok');
      },
      { annotations: { readOnlyHint: true, openWorldHint: false }, alwaysLoad: true },
    ) as unknown as AnyTool,
  ];
}
