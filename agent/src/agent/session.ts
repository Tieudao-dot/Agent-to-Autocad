import {
  query as sdkQuery,
  type HookJSONOutput,
  type Options,
  type Query,
  type SDKMessage,
  type SDKUserMessage,
} from '@anthropic-ai/claude-agent-sdk';
import type { SidecarToPlugin, UserMessage } from '../ipc/protocol.js';
import { confirmationError, createdHandles, newlyAffected } from './confirmation.js';
import { toSdkUserMessage } from './content.js';
import type { ToolBridge } from '../tools/common.js';
import { MCP_SERVER_NAME, createCadServer } from '../tools/index.js';
import { InputQueue } from './inputQueue.js';
import { SKILLS_PLUGIN_NAME, enabledSkills, librarySkills, prepareSkillsPlugin } from './skills.js';
import { viError } from './errorText.js';
import { FolderReviewTracker, REVIEW_TOOL } from './folderReview.js';
import { AutoDecide } from './autoDecide.js';
import { SelfCheckTracker } from './selfCheck.js';
import { SYSTEM_PROMPT } from './systemPrompt.js';
import { TOOL_SEARCH } from '../tools/core.js';
import { type AssistantPayload, type TurnStats, newTurnStats, noteAssistant, turnStatsLine } from './turnStats.js';

export type QueryFn = typeof sdkQuery;

export interface SessionConfig {
  emit: (msg: SidecarToPlugin) => void;
  bridge: ToolBridge;
  version: string;
  workDir: string;
  /** Folder of the skills copy under workDir (skillsFolder). */
  skillsFolder?: string;
  skillsDir?: string;
  model?: string;
  fallbackModel?: string;
  /** Effort level (low | medium | high | xhigh | max); undefined = model default. */
  effort?: string;
  log: (msg: string) => void;
  /** Called when the user cancels: pending tool calls must be failed. */
  onCancel?: () => void;
  /** Injection point for tests. */
  queryFn?: QueryFn;
}

/** Built-in Claude Code tools we never want in a CAD session (spec §5). */
/** ENABLE_TOOL_SEARCH for the CLI: on, unless CLAUDECAD_TOOL_SEARCH=0 (diagnosis: every tool sent, as up to 0.9.13). */
export function toolSearchEnv(env: NodeJS.ProcessEnv = process.env): string {
  return env.CLAUDECAD_TOOL_SEARCH === '0' ? 'false' : 'true';
}

/** What the summary of "Nén ngay" must keep: the work goes on in the same drawing after it. */
export const COMPACT_INSTRUCTIONS =
  'Keep: what the user asked and any task still in progress; values the user confirmed (scale, text heights, layers, styles); ' +
  'every note taken from the files of a folder review (file + clause / page + numbers), in full while the review goes on; ' +
  'names of layers / styles / blocks created; handles of the main objects drawn; what the user refused or corrected. ' +
  'Drop: long tool results, object lists, pictures.';

export const DISALLOWED_BUILTINS = [
  'Bash', 'BashOutput', 'KillShell', 'Write', 'Edit', 'MultiEdit', 'NotebookEdit',
  'WebSearch', 'WebFetch', 'Glob', 'Grep', 'Task', 'Agent', 'TodoWrite',
  'ExitPlanMode', 'EnterPlanMode', 'AskUserQuestion', 'SlashCommand', 'Workflow', 'Monitor',
];

const ERROR_TEXT: Record<string, string> = {
  authentication_failed: 'Chưa đăng nhập Claude. Bấm nút "Đăng nhập Claude" bên dưới và đăng nhập tài khoản Pro/Max trên trình duyệt (hoặc đặt biến môi trường ANTHROPIC_API_KEY).',
  oauth_org_not_allowed: 'Tài khoản Claude này không được phép dùng Claude Code.',
  billing_error: 'Lỗi thanh toán / hết hạn mức tài khoản Claude.',
  rate_limit: 'Đã chạm giới hạn sử dụng của gói Claude. Đợi một lúc rồi thử lại.',
  overloaded: 'Máy chủ Claude đang quá tải, thử lại sau ít phút.',
  model_not_found: 'Model không khả dụng với tài khoản này. Đặt CLAUDECAD_MODEL sang model khác (ví dụ claude-sonnet-5-5).',
  max_output_tokens: 'Câu trả lời quá dài và bị cắt.',
  account_on_hold: 'Tài khoản Claude đang bị tạm khóa. Đăng nhập claude.ai để xem chi tiết, hoặc đổi tài khoản trong ⚙ ▸ Tài khoản AI.',
  verification_required: 'Tài khoản Claude cần xác minh. Đăng nhập claude.ai trên trình duyệt để hoàn tất, rồi thử lại.',
  server_error: 'Máy chủ Claude gặp lỗi tạm thời, thử lại sau ít phút.',
  invalid_request: 'Yêu cầu gửi tới Claude không hợp lệ (có thể do ảnh hoặc tệp đính kèm quá lớn). Bớt tệp đính kèm rồi thử lại.',
  cloud_credential_error: 'Lỗi thông tin xác thực của nhà cung cấp đám mây cấu hình cho Claude.',
  unknown: 'Claude gặp lỗi không rõ nguyên nhân. Thử lại; nếu lặp lại, bấm ⚙ ▸ Gửi báo cáo lỗi.',
};

/**
 * One continuous Agent SDK conversation per chat window (spec §5): streaming
 * input keeps multi-turn context; New chat closes it and starts a fresh one.
 */
export class AgentSession {
  private q?: Query;
  private input?: InputQueue<SDKUserMessage>;
  private generation = 0;
  private turnActive = false;
  private cancelRequested = false;
  private textBlockOpen = false;
  private sessionId?: string;
  /** Resume sessionId as a copy (Save As: two drawings must not write into one conversation). */
  private forkNext = false;
  private initInfo = '';
  private lastUser = '';
  private lastConfirm?: 'yes' | 'no';
  /** Message of the running turn, re-sent once if resuming an old session fails. */
  private pending?: UserMessage;
  private resuming = false;
  private gotInit = false;
  /** Results still expected from turns abandoned by the plugin (forced end after Stop). */
  private staleResults = 0;
  private reloadPending = false;
  private turnId?: string;
  private readonly defaultModel?: string;
  // confirmation gate (see confirmation.ts): Claude asked something in the turn being answered,
  // and how many existing objects this turn changed / removed so far
  private turnAsked = false;
  /** Conversations left while their last turn asked something: a typed "đồng ý" after coming back still answers it. */
  private readonly askedIn = new Set<string>();
  private answersQuestion = false;
  /** Existing objects this turn changed / removed, and objects it created (distinct handles). */
  private touchedThisTurn = new Set<string>();
  private createdThisTurn = new Set<string>();
  /** Self-check before the turn reports done: changes vs. verify_drawing of this turn (selfCheck.ts). */
  private readonly selfCheck = new SelfCheckTracker();
  /** "Tự động làm": nothing is asked after the plan, what was decided is reported (autoDecide.ts). */
  private readonly auto = new AutoDecide();
  /** Thorough folder review: every file handed out by the plugin before the turn may end (folderReview.ts). */
  private readonly review = new FolderReviewTracker();
  /** The turn produced text (a turn without any, e.g. one that hit the usage limit, answered nothing). */
  private turnHadText = false;
  private lastPlan?: 'approved';
  /** The turn's assistant.error code (already shown in Vietnamese, with its own card). */
  private turnErrorCode?: string;
  // next-step buttons: Claude called suggest_next_steps this turn → the SDK's predicted prompt is not shown too
  private toolSuggested = false;
  /** "Nén ngay" is running: its /compact message must not show as a turn, its text is not streamed. */
  private compacting = false;
  private compactPre?: number;
  private compactPost?: number;
  /** Conversation size after the last request (input incl. cache + output), sent with turn_end. */
  private contextTokens = 0;
  /** Title of the SDK session (never shown: the palette names chats by drawing); set so the SDK does not generate one. */
  private sessionTitle = 'ClaudeCAD';
  /** ToolSearch calls of the turn: loads of deferred tools (logged with the turn's usage). */
  private toolSearches = 0;
  /**
   * Sizes of the turn for telling thinking apart from what Claude wrote (docs/ke-hoach-giam-token-dot-4.md §11,
   * việc B): the API's output counts both. Only numbers are logged, never the chat's text.
   */
  private turnStats = newTurnStats();
  /** Model the init message named (the one the CLI started with). */
  private initModel = '';
  /** When the last turn ended (gap to the next one: the prompt cache lives 5 min / 1 h). */
  private lastTurnEndAt = 0;
  private suggestionsOn = true;
  // skills per chat: the list the palette sent (undefined = an older plugin → skills.json), the list the
  // running Claude process was started with, and the list of the previous message of this conversation
  private chatSkills?: string[];
  private loadedSkillsKey?: string;
  /** The chat has a work folder: the folder_* tools are in the server (buildOptions). */
  private folderOn = false;
  /** A message of this conversation carried a long attached file: attached_read stays in the server until a new chat. */
  private filesOn = false;
  /** The user named another chat tab in this conversation: send_to_tab stays in the server until a new chat. */
  private tabsOn = false;
  private lastSentSkills?: string[];
  /** Skills last sent per conversation: the "−" / "+" note survives a switch to another drawing and back. */
  private readonly skillsBySession = new Map<string, string[]>();

  /** Model in use now (one-shot questions use the same one). */
  get model(): string | undefined {
    return this.cfg.model;
  }

  constructor(private readonly cfg: SessionConfig) {
    this.defaultModel = cfg.model;
  }

  get busy(): boolean {
    return this.turnActive;
  }

  /** Text of the user message of the current/last turn (used by the confirmation gate). */
  get lastUserText(): string {
    return this.lastUser;
  }

  /** True when the current turn was started by the "Đồng ý" button of a confirmation card. */
  get lastUserConfirmed(): boolean {
    return this.lastConfirm === 'yes';
  }

  /**
   * Confirmation gate for a tool call of the running turn: an error text for Claude when the call must
   * be confirmed first (the count is cumulative over the turn), otherwise undefined (and the call is counted).
   */
  gate(tool: string, params: Record<string, unknown>): string | undefined {
    const g = {
      userText: this.lastUser,
      answersQuestion: this.answersQuestion,
      confirmedByButton: this.lastConfirm === 'yes' || this.lastPlan === 'approved',
      touched: this.touchedThisTurn,
      created: this.createdThisTurn,
    };
    const err = this.auto.on ? undefined : confirmationError(tool, params, g);
    if (err) {
      this.turnAsked = true; // Claude now asks: the user's next "đồng ý" answers it
      return err;
    }
    for (const h of newlyAffected(tool, params, g)) this.touchedThisTurn.add(h);
    return undefined;
  }

  /** After a tool call: objects it created in this turn are the user's request itself, never "existing" ones. */
  noteResult(tool: string, params: Record<string, unknown>, resp: { ok: boolean; result?: unknown }): void {
    this.selfCheck.note(tool, params, resp);
    this.review.note(tool, resp);
    this.auto.noteOutput(tool, resp.ok);
    if (!resp.ok) return;
    const bulk = this.auto.noteChange(tool, params, resp.result, this.createdThisTurn);
    if (bulk) this.cfg.emit(bulk);
    for (const h of createdHandles(tool, params, resp.result)) this.createdThisTurn.add(h);
  }

  /**
   * Stop hook: Claude wants to end the turn. A turn that changed the drawing must run verify_drawing after its
   * last change and fix what it reports (at most MAX_FIX_ROUNDS rounds) before it may report "xong".
   */
  onStop(): HookJSONOutput {
    const d = this.selfCheck.stopDecision(this.cancelRequested || !this.turnActive);
    if (!d.block) {
      if (this.selfCheck.endsWithIssues) this.cfg.log(`self-check: turn ends with ${this.selfCheck.issues} issue(s) left`);
      const v = this.review.stopDecision(this.cancelRequested || !this.turnActive);
      if (!v.block) {
        const owed = this.cancelRequested || !this.turnActive ? undefined : this.auto.stopReason();
        return owed ? { decision: 'block', reason: owed } : {};
      }
      this.cfg.log(`folder review: turn held back (${this.review.state}, ${this.review.remaining} file(s) left)`);
      return { decision: 'block', reason: v.reason };
    }
    this.cfg.log(`self-check: turn held back (${this.selfCheck.verifiedAt < this.selfCheck.writes ? 'not verified' : `${this.selfCheck.issues} issue(s)`})`);
    return { decision: 'block', reason: d.reason };
  }

  /** The Stop hook itself: when a review is left open anyway, the plugin still tells the user which files were not read. */
  private async endTurn(): Promise<HookJSONOutput> {
    const out = this.onStop();
    if (!('decision' in out) && this.turnActive && !this.cancelRequested && this.review.needsReport) {
      this.cfg.log('folder review: the turn ends before the end of the list');
      await this.cfg.bridge.call(REVIEW_TOOL, { report: true });
    }
    return out;
  }

  /** Options handed to query(); exported for tests and documentation. */
  buildOptions(resume?: string): Options {
    const server = createCadServer(this.cfg.bridge, this.cfg.version, (req) => {
      if (req.type === 'suggestions') this.toolSuggested = true;
      if (req.type === 'confirm_request' || req.type === 'plan_request') this.turnAsked = true; // a card asks too
      this.cfg.emit(req);
    }, this.folderOn, this.filesOn, this.auto, this.tabsOn);
    const plugin = prepareSkillsPlugin(this.cfg.skillsDir, this.cfg.workDir, this.chatSkills, this.cfg.skillsFolder);
    this.loadedSkillsKey = skillsKey(this.chatSkills);
    if (plugin) this.cfg.log(`skills loaded: ${plugin.skills.join(', ') || '(none)'}`);

    const options: Options = {
      cwd: this.cfg.workDir,
      systemPrompt: SYSTEM_PROMPT,
      model: this.cfg.model,
      ...this.fallbackOption(),
      ...(this.cfg.effort ? { effort: this.cfg.effort as Options['effort'] } : {}),
      mcpServers: { [MCP_SERVER_NAME]: server },
      strictMcpConfig: true,
      // Base tool set: only Read (to read skill files), Skill and ToolSearch. Everything CAD comes from our MCP server;
      // only the core tools are sent every request, the others load through ToolSearch (tools/core.ts).
      tools: ['Read', 'Skill', TOOL_SEARCH],
      disallowedTools: DISALLOWED_BUILTINS,
      // Auto-allow our tools; Read ONLY inside the generated skills plugin (relative to cwd = workDir).
      // Anything else is denied without prompting (dontAsk): text inside a received drawing cannot make
      // Claude read credentials or other files of this PC.
      allowedTools: [`mcp__${MCP_SERVER_NAME}`, `mcp__${MCP_SERVER_NAME}__*`, `Read(./${this.cfg.skillsFolder ?? SKILLS_PLUGIN_NAME}/**)`, 'Skill', TOOL_SEARCH],
      permissionMode: 'dontAsk',
      permissionPrompts: 'none',
      // Isolation: ignore ~/.claude settings, CLAUDE.md, project MCP configs.
      settingSources: [],
      plugins: plugin ? [{ type: 'local', path: plugin.pluginDir, skipMcpDiscovery: true }] : [],
      // Only the ClaudeCAD skills — not whatever else is installed for Claude Code on this machine.
      skills: plugin ? plugin.skills.map((s) => `${SKILLS_PLUGIN_NAME}:${s}`) : [],
      includePartialMessages: true,
      // self-check before reporting done (docs/ke-hoach-tu-kiem.md)
      hooks: { Stop: [{ hooks: [async () => this.endTurn()] }] },
      // No SDK next-prompt prediction: Claude's own suggest_next_steps gives the buttons. The SDK version re-sent
      // the whole chat after every turn, ~1/5 of a small turn (docs/ke-hoach-giam-token-dot-4.md, T2).
      promptSuggestions: false,
      // A fixed title: without it the SDK sends a title request with every message (T1). The palette names chats itself.
      title: this.sessionTitle,
      persistSession: true,
      stderr: (data) => this.cfg.log(`[claude] ${data.trimEnd()}`),
      // deferred tools (docs/ke-hoach-giam-token-tool.md, P3); CLAUDECAD_TOOL_SEARCH=0 sends every tool (diagnosis only)
      env: { ...process.env, CLAUDE_AGENT_SDK_CLIENT_APP: `claudecad/${this.cfg.version}`, ENABLE_TOOL_SEARCH: toolSearchEnv() },
    };
    if (resume) {
      options.resume = resume;
      if (this.forkNext) options.forkSession = true;
    }
    return options;
  }

  private ensureStarted(): void {
    if (this.q) return;
    const gen = ++this.generation;
    const input = new InputQueue<SDKUserMessage>();
    const queryFn = this.cfg.queryFn ?? sdkQuery;
    // After an unexpected end of the Claude process (or when switching back to a
    // drawing) we resume the same conversation.
    const resume = this.sessionId;
    this.resuming = !!resume;
    this.gotInit = false;
    this.staleResults = 0; // results of an older Claude process never reach this one
    const q = queryFn({ prompt: input, options: this.buildOptions(resume) });
    this.q = q;
    this.input = input;
    void this.consume(q, gen);
  }

  /** Sends one user turn (plain text form, kept for callers and tests). */
  send(text: string, drawing?: string): void {
    this.sendMessage({ type: 'user_message', text, ...(drawing ? { drawing } : {}) });
  }

  /** Sends one user turn with attachments / context from the palette. */
  sendMessage(msg: UserMessage): void {
    if (this.turnActive) {
      // The plugin only sends when it considers the previous turn over (e.g. it force-ended a
      // turn after Stop). Abandon that turn here too instead of rejecting the new message,
      // otherwise the palette would wait forever for a turn_end.
      this.cfg.log('new message while a turn is active: abandoning the previous turn');
      this.cfg.onCancel?.();
      // its result (if any) comes before the next turn's "init", which resets the count
      this.staleResults++;
      void this.q?.interrupt().catch(() => {});
      this.turnActive = false;
      this.cancelRequested = false;
      this.textBlockOpen = false;
    }
    // Skills per chat: the skill list is fixed when a Claude process starts, so a changed list ("−" / "+" in
    // the palette, or another drawing's chat) restarts it — resuming the SAME conversation, context kept.
    let removed: string[] = [];
    let added: string[] = [];
    if (msg.skills) {
      if (this.q && this.loadedSkillsKey !== skillsKey(msg.skills)) this.closeQuery();
      this.chatSkills = msg.skills;
      const prev = (this.sessionId ? this.skillsBySession.get(this.sessionId) : undefined) ?? this.lastSentSkills;
      if (prev) {
        removed = prev.filter((x) => !msg.skills!.includes(x));
        added = msg.skills.filter((x) => !prev.includes(x));
      }
    }
    // Work folder per chat: the folder tools exist only while the chat has one, so a change restarts Claude (same conversation).
    const folderOn = !!msg.folder;
    if (this.q && this.folderOn !== folderOn) this.closeQuery();
    this.folderOn = folderOn;
    // Long attached files are read with attached_read: loaded when one first arrives (a restart of Claude, same conversation)
    if (!this.filesOn && msg.attachments?.files?.some((f) => f.mode === 'tool')) {
      this.filesOn = true;
      if (this.q) this.closeQuery();
    }
    if (!this.tabsOn && msg.context?.tabs) {
      this.tabsOn = true;
      if (this.q) this.closeQuery();
    }
    if (msg.drawing && !this.q) this.sessionTitle = `ClaudeCAD · ${msg.drawing}`.slice(0, 120);
    // a new conversation, a saved one continued by a new Claude process (other drawing, restart), or the same process
    const start: TurnStats['start'] = this.q ? 'same process' : this.sessionId ? 'resume' : 'new chat';
    try {
      this.ensureStarted();
    } catch (err) {
      this.cfg.emit({ type: 'turn_end', error: `Không khởi tạo được phiên Claude: ${viError(err, this.cfg.log)}` });
      return; // the list is remembered only once Claude really started with it (the note is not lost)
    }
    if (msg.skills) {
      this.lastSentSkills = msg.skills;
      if (this.sessionId) this.skillsBySession.set(this.sessionId, msg.skills);
    }
    this.turnActive = true;
    this.cancelRequested = false;
    // this message answers what the previous turn asked; a previous turn that produced nothing (usage limit,
    // error) asked nothing new: what it answered (e.g. a resent "đồng ý") still stands
    // a message passed on from another chat tab answers nothing: an "đồng ý" in it is not the user's approval here
    this.answersQuestion = !msg.context?.from_tab && (this.turnAsked || (!this.turnHadText && this.answersQuestion));
    this.turnAsked = false;
    this.turnHadText = false;
    this.touchedThisTurn = new Set();
    this.createdThisTurn = new Set();
    this.selfCheck.reset();
    this.auto.start(msg.context?.auto_decide === true, msg.context?.ask_level === 'careful');
    this.review.start(msg.text, this.folderOn);
    this.lastPlan = msg.plan;
    this.turnErrorCode = undefined;
    this.toolSuggested = false;
    this.toolSearches = 0;
    this.turnStats = { ...newTurnStats(), start, gapS: this.lastTurnEndAt ? Math.round((Date.now() - this.lastTurnEndAt) / 1000) : undefined };
    this.suggestionsOn = msg.context?.suggestions !== false;
    this.lastUser = msg.text;
    this.lastConfirm = msg.confirm;
    this.turnId = msg.turn_id;
    this.pending = msg;
    this.input!.push(toSdkUserMessage({
      ...msg,
      ...(removed.length ? { skills_removed: removed } : {}),
      ...(added.length ? { skills_added: added } : {}),
    }));
  }

  /**
   * The fallback model for the next query. The SDK refuses to start a session whose fallback is the main model
   * ("Fallback model cannot be the same as the main model"), which happened when the user picked in ⚙ the model
   * configured as fallback, or when both environment variables name the same model. Then the configured main
   * model becomes the fallback; when that is the same model too, the session starts without a fallback.
   */
  private fallbackOption(): { fallbackModel?: string } {
    const fallback = pickFallbackModel(this.cfg.model, this.cfg.fallbackModel, this.defaultModel);
    if (fallback !== this.cfg.fallbackModel) this.cfg.log(`fallback model ${fallback ?? 'none'} (main model ${this.cfg.model} = configured fallback)`);
    return fallback ? { fallbackModel: fallback } : {};
  }

  /** Model / effort from the palette's settings; applied live when a query is running. */
  async setOptions(opts: { model?: string; effort?: string }): Promise<void> {
    // "default" = back to the configured model / the model's own default effort
    const model = opts.model === 'default' ? this.defaultModel : opts.model;
    const resetEffort = opts.effort === 'default';
    if (opts.model) this.cfg.model = model;
    if (opts.effort) this.cfg.effort = resetEffort ? undefined : opts.effort;
    const q = this.q;
    // the running process was started with the configured fallback: switching it to that same model live would
    // pair a main model with itself, so start the next message in a new process (resumed) with another fallback
    if (q && opts.model && sameModel(model, this.cfg.fallbackModel) && !this.turnActive) {
      this.closeQuery();
    } else if (q) {
      try {
        if (opts.model) await q.setModel(model);
        if (opts.effort) await q.applyFlagSettings({ effortLevel: (resetEffort ? null : opts.effort) as never });
      } catch (err) {
        this.cfg.log(`set_options failed live, will apply on next session: ${(err as Error).message}`);
        if (!this.turnActive) this.closeQuery(); // next message starts a query with the new options (resumed)
      }
    }
    this.cfg.emit({ type: 'options', ...(this.cfg.model ? { model: this.cfg.model } : {}), ...(this.cfg.effort ? { effort: this.cfg.effort } : {}) });
  }

  /**
   * Skills changed in the palette. The skill list is fixed when a Claude process starts, so
   * the next message starts a new process that resumes the SAME conversation (context kept)
   * with the new skills. During a turn this waits until the turn ends.
   */
  reloadSkills(): void {
    if (this.turnActive) this.reloadPending = true;
    else this.closeQuery(); // sessionId is kept → resumed on the next message
    const loaded = this.chatSkills ? librarySkills(this.cfg.skillsDir).filter((x) => this.chatSkills!.includes(x)) : enabledSkills(this.cfg.skillsDir);
    this.cfg.emit({ type: 'skills_reloaded', skills: loaded });
  }

  /**
   * "Nén ngay" (palette, above CompactAdvice.Threshold): sends the SDK's /compact command as a hidden message.
   * The CLI replaces the history by a summary; answers compact_end with the sizes before / after.
   */
  compact(): void {
    const fail = (error: string) => this.cfg.emit({ type: 'compact_end', ok: false, error });
    if (this.turnActive || this.compacting) return fail('CAD đang làm, chờ lượt xong rồi nén.');
    if (!this.q && !this.sessionId) return fail('Chưa có hội thoại để nén.');
    try {
      this.ensureStarted();
    } catch (err) {
      return fail(`Không khởi tạo được phiên Claude: ${viError(err, this.cfg.log)}`);
    }
    this.compacting = true;
    this.compactPre = this.compactPost = undefined;
    this.input!.push({ type: 'user', message: { role: 'user', content: `/compact ${COMPACT_INSTRUCTIONS}` }, parent_tool_use_id: null });
  }

  /** A compaction that cannot finish (chat switched, Claude process ended) still releases the palette. */
  private abortCompact(error: string): void {
    if (!this.compacting) return;
    this.compacting = false;
    this.cfg.emit({ type: 'compact_end', ok: false, error });
  }

  /** Per-drawing conversations: continue the given session (or a fresh one) on the next message. */
  switchTo(sessionId: string | undefined, fork = false): void {
    this.abortCompact('Đã chuyển sang hội thoại khác trước khi nén xong.');
    this.contextTokens = 0;
    if (this.turnActive) {
      this.cfg.onCancel?.();
      this.finishTurn({ cancelled: true });
    }
    this.closeQuery();
    this.turnActive = false;
    if (this.sessionId) {
      if (this.turnAsked) this.askedIn.add(this.sessionId);
      else this.askedIn.delete(this.sessionId);
    }
    // nothing asked in the other conversation carries over; what this one asked itself before still stands
    this.turnAsked = !!sessionId && !fork && this.askedIn.has(sessionId);
    this.answersQuestion = false;
    this.review.forget();
    this.turnHadText = true;
    // the list that conversation was last sent (its "−" / "+" note stays right); unknown → no note
    this.lastSentSkills = sessionId ? this.skillsBySession.get(sessionId) : undefined;
    this.sessionId = sessionId;
    this.forkNext = fork && !!sessionId;
  }

  /** Stop button: interrupts the running turn cleanly (spec §5). */
  async cancel(): Promise<void> {
    if (!this.turnActive || !this.q) return;
    this.cancelRequested = true;
    this.cfg.onCancel?.();
    const gen = this.generation;
    try {
      await this.q.interrupt();
    } catch (err) {
      this.cfg.log(`interrupt failed: ${(err as Error).message}`);
    }
    // The SDK normally ends the turn with a result message; make sure the UI is released.
    setTimeout(() => {
      if (gen === this.generation && this.turnActive && this.cancelRequested) {
        // the interrupted turn's result may still come: it must not end the user's next turn
        this.staleResults++;
        this.finishTurn({ cancelled: true });
      }
    }, 3000).unref?.();
  }

  /** New chat: drop the conversation and start a fresh one on the next message. */
  reset(): void {
    this.abortCompact('Đã mở đoạn chat mới trước khi nén xong.');
    this.contextTokens = 0;
    if (this.turnActive) {
      this.cfg.onCancel?.();
      this.finishTurn({ cancelled: true });
    }
    this.closeQuery();
    this.sessionId = undefined;
    this.tabsOn = false;
    this.filesOn = false; // attached files belong to the old chat
    this.turnActive = false;
    this.turnAsked = false;
    this.answersQuestion = false; // another conversation: nothing asked there carries over
    this.review.forget();
    this.turnHadText = true;
    this.lastSentSkills = undefined;
    this.cfg.emit({ type: 'session_reset' });
  }

  close(): void {
    this.closeQuery();
  }

  private closeQuery(): void {
    this.generation++;
    const q = this.q;
    this.q = undefined;
    this.input?.close();
    this.input = undefined;
    try {
      q?.close();
    } catch {
      /* ignore */
    }
  }

  private async consume(q: Query, gen: number): Promise<void> {
    try {
      for await (const msg of q) {
        if (gen !== this.generation) break;
        this.onMessage(msg);
      }
    } catch (err) {
      if (gen === this.generation) {
        this.cfg.log(`query failed: ${(err as Error).stack ?? err}`);
        if (this.resuming && !this.gotInit && this.pending && this.turnActive) {
          // The saved conversation could not be resumed (deleted / incompatible): start fresh and re-send.
          const msg = this.pending;
          this.cfg.emit({ type: 'agent_error', message: 'Không khôi phục được cuộc chat cũ của bản vẽ này; tớ bắt đầu cuộc chat mới.' });
          this.q = undefined;
          this.input?.close();
          this.input = undefined;
          this.sessionId = undefined;
          this.turnActive = false;
          this.sendMessage(msg);
          return;
        }
        this.cfg.emit({ type: 'agent_error', message: `Phiên Claude bị lỗi: ${viError(err)}` });
      }
    } finally {
      if (gen === this.generation) {
        // The Claude process ended. Next send() starts a new one (resuming the conversation).
        this.q = undefined;
        this.input?.close();
        this.input = undefined;
        if (this.turnActive) this.finishTurn({ error: 'Tiến trình Claude kết thúc bất thường. Gửi lại yêu cầu để tiếp tục.' });
        this.abortCompact('Tiến trình Claude kết thúc trước khi nén xong; lịch sử giữ nguyên.');
      }
    }
  }

  private finishTurn(end: { error?: string; cancelled?: boolean; usage?: { input_tokens: number; output_tokens: number; session_cost_usd?: number } }): void {
    if (this.textBlockOpen) {
      this.textBlockOpen = false;
      this.cfg.emit({ type: 'agent_text_end' });
    }
    this.turnActive = false;
    this.cancelRequested = false;
    this.lastTurnEndAt = Date.now();
    this.cfg.emit({ type: 'turn_end', ...(this.turnId ? { turn_id: this.turnId } : {}), ...end, ...(this.contextTokens > 0 ? { context_tokens: this.contextTokens } : {}) });
    if (this.reloadPending) {
      this.reloadPending = false;
      this.closeQuery();
    }
  }

  /** Translates SDK events into palette events (spec §5 "Streaming ra UI"). */
  onMessage(msg: SDKMessage): void {
    // the summary written by /compact is not Claude's answer to the user
    if (this.compacting && (msg.type === 'stream_event' || msg.type === 'assistant')) return;
    if (msg.type === 'assistant' && msg.parent_tool_use_id === null) {
      const u = (msg.message as unknown as { usage?: Record<string, number> } | undefined)?.usage;
      if (u) this.contextTokens = (u.input_tokens ?? 0) + (u.cache_read_input_tokens ?? 0) + (u.cache_creation_input_tokens ?? 0) + (u.output_tokens ?? 0);
    }
    if (msg.type === 'system' && (msg as { subtype?: string }).subtype === 'compact_boundary') {
      const meta = (msg as { compact_metadata?: { pre_tokens?: number; post_tokens?: number } }).compact_metadata ?? {};
      if (typeof meta.pre_tokens === 'number') this.compactPre = meta.pre_tokens;
      if (typeof meta.post_tokens === 'number') this.compactPost = meta.post_tokens;
      return;
    }
    switch (msg.type) {
      case 'system':
        if (msg.subtype === 'init') {
          // emitted at the start of every turn: results of abandoned turns all came before it
          this.staleResults = 0;
          if (this.lastSentSkills && !this.skillsBySession.has(msg.session_id)) this.skillsBySession.set(msg.session_id, this.lastSentSkills);
          if (msg.session_id !== this.sessionId) this.forkNext = false; // the copy exists: from now on resume it normally
          this.sessionId = msg.session_id;
          this.gotInit = true;
          this.initModel = msg.model;
          this.cfg.emit({ type: 'session_info', session_id: msg.session_id, model: msg.model });
          const auth = !msg.apiKeySource || msg.apiKeySource === 'none' || msg.apiKeySource === 'oauth' ? 'Claude login' : 'API key';
          this.initInfo = `${msg.model} · ${auth}`;
          this.cfg.log(
            `init session=${msg.session_id} model=${msg.model} tools=${msg.tools.length} skills=[${(msg.skills ?? []).join(', ')}]`,
          );
          this.cfg.emit({ type: 'ready', info: this.initInfo, version: this.cfg.version });
        }
        return;

      case 'stream_event': {
        if (msg.parent_tool_use_id) return; // subagent output is not shown
        const ev = msg.event;
        if (ev.type === 'content_block_delta' && ev.delta.type === 'text_delta') {
          this.textBlockOpen = true;
          this.turnHadText = true;
          if (ev.delta.text.includes('?')) this.turnAsked = true;
          this.cfg.emit({ type: 'agent_text', delta: ev.delta.text });
        } else if (ev.type === 'content_block_stop' && this.textBlockOpen) {
          this.textBlockOpen = false;
          this.cfg.emit({ type: 'agent_text_end' });
        }
        return;
      }

      case 'assistant':
        if (msg.parent_tool_use_id === null && Array.isArray(msg.message?.content)) {
          for (const b of msg.message.content as Array<{ type?: string; name?: string }>) if (b.type === 'tool_use' && b.name === TOOL_SEARCH) this.toolSearches++;
          if (this.turnActive && !this.compacting) noteAssistant(this.turnStats, msg.message as unknown as AssistantPayload);
        }
        if (msg.error && msg.parent_tool_use_id === null) {
          this.turnErrorCode = msg.error;
          this.cfg.emit({ type: 'agent_error', message: ERROR_TEXT[msg.error] ?? ERROR_TEXT.unknown!, code: msg.error });
        }
        return;

      case 'prompt_suggestion': {
        const text = (msg as { suggestion?: string }).suggestion?.trim();
        // Claude's own suggest_next_steps buttons win; none at all when the user turned them off
        if (text && !this.toolSuggested && this.suggestionsOn) this.cfg.emit({ type: 'suggestions', items: [text], source: 'sdk' });
        return;
      }

      case 'rate_limit_event': {
        const i = msg.rate_limit_info;
        this.cfg.emit({
          type: 'rate_limit',
          status: i.status,
          ...(typeof i.utilization === 'number' ? { utilization: i.utilization } : {}),
          ...(typeof i.resetsAt === 'number' ? { resets_at: i.resetsAt } : {}),
          ...(i.rateLimitType ? { limit_type: i.rateLimitType } : {}),
        });
        return;
      }

      case 'result': {
        if (this.staleResults > 0) {
          this.staleResults--; // result of an abandoned turn
          return;
        }
        if (this.compacting) {
          this.compacting = false;
          const ok = msg.subtype === 'success' && !msg.is_error && this.compactPost !== undefined;
          if (ok) this.contextTokens = this.compactPost!;
          this.cfg.log(`compact: ${ok ? `${this.compactPre ?? '?'} → ${this.compactPost} tokens` : 'failed'}`);
          this.cfg.emit({
            type: 'compact_end', ok,
            ...(this.compactPre !== undefined ? { pre_tokens: this.compactPre } : {}),
            ...(this.compactPost !== undefined ? { post_tokens: this.compactPost } : {}),
            ...(ok ? {} : { error: typeof (msg as { result?: unknown }).result === 'string' && (msg as { result: string }).result.trim() ? (msg as { result: string }).result.trim().slice(0, 300) : 'CAD không nén được hội thoại; lịch sử giữ nguyên.' }),
          });
          return;
        }
        if (!this.turnActive) return;
        const u = ((msg as unknown as { usage?: Record<string, number> }).usage ?? {}) as Record<string, number>;
        const usage = {
          input_tokens: (u.input_tokens ?? 0) + (u.cache_read_input_tokens ?? 0) + (u.cache_creation_input_tokens ?? 0),
          output_tokens: u.output_tokens ?? 0,
          ...(typeof msg.total_cost_usd === 'number' ? { session_cost_usd: msg.total_cost_usd } : {}),
        };
        // the prompt cache and the deferred-tool loads of the turn, for checking docs/ke-hoach-giam-token-tool.md on real machines
        this.cfg.log(
          `usage: input ${u.input_tokens ?? 0}, cache read ${u.cache_read_input_tokens ?? 0}, cache write ${u.cache_creation_input_tokens ?? 0}, ` +
            `output ${u.output_tokens ?? 0}, tool searches ${this.toolSearches}`,
        );
        // the same turn in detail, for docs/ke-hoach-giam-token-dot-4.md §11 (npm run read-usage reads both lines)
        this.cfg.log(turnStatsLine(this.turnStats, this.initModel, this.cfg.effort, (msg as { num_turns?: number }).num_turns));
        this.pending = undefined;
        if (this.cancelRequested) {
          this.finishTurn({ cancelled: true, usage });
        } else if (msg.subtype !== 'success') {
          const why =
            msg.subtype === 'error_max_turns' ? 'Lượt quá dài (vượt số bước tối đa).' :
            msg.subtype === 'error_max_budget_usd' ? 'Vượt ngân sách chi phí của lượt.' :
            'Lỗi khi thực thi lượt.';
          this.finishTurn({ error: why, usage });
        } else if (msg.is_error && this.turnErrorCode) {
          // the error was already reported (Vietnamese text, login / limit card): no second English card
          this.finishTurn({ usage });
        } else if (msg.is_error) {
          // "success" + is_error: the turn ended on an API error, its text is in result
          const text = typeof msg.result === 'string' && msg.result.trim() ? `Claude trả về lỗi API: ${viError(msg.result, this.cfg.log)}.` : 'Claude trả về lỗi API.';
          this.finishTurn({ error: text, usage });
        } else {
          this.finishTurn({ usage });
        }
        return;
      }

      default:
        return;
    }
  }
}

/** Same skills in any order → same key; undefined (skills.json) has its own key. */
function skillsKey(list: string[] | undefined): string {
  return list ? [...list].sort().join(',') : '(enabled)';
}

/** Same model id, ignoring case and spaces; an empty / missing id is never the same as another. */
export function sameModel(a?: string, b?: string): boolean {
  const x = (a ?? '').trim().toLowerCase();
  const y = (b ?? '').trim().toLowerCase();
  return x !== '' && x === y;
}

/**
 * The fallback model to give the SDK, never the main model itself: the configured fallback when it differs from
 * the main model, else the configured main model (the user picked the fallback model in ⚙), else none.
 */
export function pickFallbackModel(model: string | undefined, fallback: string | undefined, defaultModel: string | undefined): string | undefined {
  if (!fallback || !fallback.trim()) return undefined;
  if (!sameModel(model, fallback)) return fallback;
  if (defaultModel && defaultModel.trim() && !sameModel(model, defaultModel)) return defaultModel;
  return undefined;
}
