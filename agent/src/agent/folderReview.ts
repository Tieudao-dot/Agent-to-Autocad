/**
 * Thorough review of the work folder (FB-8, docs/ke-hoach-du-an-tai-lieu-ban-ve-goc.md mục 18).
 *
 * The plugin keeps the list of files and hands out their content one step at a time (folder_review), so Claude never
 * picks which files to read. This tracker makes sure the steps are actually taken: when the user asks for a review,
 * the Stop hook does not let the turn end before folder_review ran to the end of the list (or to the per-turn budget).
 */
export const REVIEW_TOOL = 'folder_review';
/** Blocks in a row without a new review step; after that the turn may end and the plugin reports what was not read. */
export const MAX_REVIEW_NAGS = 3;

export type ReviewDecision = { block: false } | { block: true; reason: string };

/** Vietnamese without accents, lower case. */
function fold(s: string): string {
  return s.normalize('NFD').replace(/[\u0300-\u036f]/g, '').replace(/đ/g, 'd').replace(/Đ/g, 'd').toLowerCase();
}

const DOCS = '(?:file|tai lieu|ho so|van ban|thu muc|folder|quy chuan|tieu chuan)';
const EVERY = '(?:het|toan bo|tat ca|moi|tung|cac|ca|nhung)';
const VERB = '(?:doc|kiem tra|check|review|xem xet|xem ky|xem het|tong hop|doi chieu|phan tich)';
const REVIEW: RegExp[] = [
  new RegExp(`\\bra soat\\b.{0,60}\\b${DOCS}\\b`),
  new RegExp(`\\b${VERB}\\b.{0,30}\\b${EVERY}\\b.{0,20}\\b${DOCS}\\b`),
  new RegExp(`\\b${VERB}\\b.{0,20}\\b(?:thu muc|folder)\\b`),
  new RegExp(`\\b(?:list|liet ke|lap|tong hop|rut|trich)\\b.{0,30}\\bquy tac\\b.{0,60}\\b(?:${DOCS}|du an)\\b`),
  new RegExp(`\\b${DOCS}\\b.{0,60}\\b(?:list|liet ke|lap|tong hop|rut|trich)\\b.{0,30}\\bquy tac\\b`),
];
/** "which files are there" is a listing question, not a review. */
const LISTING = new RegExp(`\\b(?:bao nhieu|co nhung|co cac|gom nhung|gom cac)\\s+${DOCS}\\b`);
/** One named file ("đọc QCVN06.docx") without "all": only that file. */
const NAMED_FILE = /[\w)\]-]\.(?:docx?|docm|xlsx?|xlsm|pptx|pdf|dwg|dxf|dwt|txt|csv|rtf|html?|e2k|s2k|xml)\b/;
const ALL_WORDS = /\b(?:het|toan bo|tat ca|moi|tung file|ca thu muc)\b/;

/** Does the user's message ask to go through the documents of the folder? */
export function asksForReview(text: string): boolean {
  const t = fold(text.slice(0, 2000)).replace(/\s+/g, ' ');
  if (NAMED_FILE.test(t) && !ALL_WORDS.test(t)) return false;
  if (LISTING.test(t) && !/\bra soat\b/.test(t)) return false;
  return REVIEW.some((r) => r.test(t));
}

const CONTINUES = /\b(?:doc|ra soat|xem|lam) (?:tiep|not)\b/;

export class FolderReviewTracker {
  /** The message asks for a review: folder_review must run in this turn. */
  required = false;
  /** Last state the plugin answered in this turn. */
  state: 'none' | 'more' | 'paused' | 'done' = 'none';
  remaining = 0;
  nags = 0;
  /** The tool itself failed (no folder, feature off): do not insist. */
  failed = false;
  /** The previous review of this chat stopped at the budget. */
  private unfinished = false;

  /** A new message. */
  start(text: string, folderOn: boolean): void {
    const goesOn = this.unfinished && CONTINUES.test(fold(text));
    this.required = folderOn && (goesOn || asksForReview(text));
    this.state = 'none';
    this.remaining = 0;
    this.nags = 0;
    this.failed = false;
  }

  /** Another conversation. */
  forget(): void {
    this.unfinished = false;
    this.start('', false);
  }

  note(tool: string, resp: { ok: boolean; result?: unknown }): void {
    if (tool !== REVIEW_TOOL) return;
    if (!resp.ok) {
      this.failed = true;
      return;
    }
    const r = (resp.result ?? {}) as { state?: unknown; progress?: { remaining?: unknown } };
    if (r.state !== 'more' && r.state !== 'paused' && r.state !== 'done') return;
    this.failed = false;
    this.nags = 0;
    this.state = r.state;
    this.remaining = typeof r.progress?.remaining === 'number' ? r.progress.remaining : 0;
    this.unfinished = r.state !== 'done';
  }

  /** The review was asked for or begun, and the list is not at its end. */
  get open(): boolean {
    return this.state === 'more' || (this.required && this.state === 'none');
  }

  stopDecision(cancelled: boolean): ReviewDecision {
    if (cancelled || this.failed || !this.open || this.nags >= MAX_REVIEW_NAGS) return { block: false };
    this.nags++;
    return {
      block: true,
      reason:
        this.state === 'none'
          ? `The user asked to go through the documents of the work folder, but ${REVIEW_TOOL} has not run. Call ${REVIEW_TOOL} now (load it with ToolSearch if needed) and keep calling it until state is "done" or "paused". Reading a few files you picked yourself does not count. Only then answer.`
          : `${REVIEW_TOOL} still has ${this.remaining} file(s) to hand out. Call it again now, until state is "done" or "paused"; no file may be skipped because it looks unimportant. Only then answer.`,
    };
  }

  /** The turn ends with the list still open: the plugin must show the user what was not read. */
  get needsReport(): boolean {
    return this.open && !this.failed;
  }
}
