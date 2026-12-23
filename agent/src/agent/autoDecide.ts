import { affectedHandles, CONFIRM_THRESHOLD, createdHandles } from './confirmation.js';
import type { AutoDecisionMessage } from '../ipc/protocol.js';

/**
 * "Tự động làm" (FB-24, docs/spec-tu-dong-lam.md): the user ticked the box next to Gửi, so nothing is asked after the plan.
 * With the box off (`on` = false) every gate works as before; only questions Claude itself marks as medium are not shown (FB-26,
 * docs/spec-muc-do-cau-hoi.md), unless the user chose "Hỏi kỹ".
 */
export class AutoDecide {
  on = false;
  /** "Hỏi kỹ" (⚙): only small points are decided without asking. */
  careful = false;
  /** Questions Claude wanted to ask and whose own answer it has not recorded yet. */
  private owed = 0;
  private nagged = false;
  private seq = 0;
  private modified = new Set<string>();
  private erased = new Set<string>();

  start(on: boolean, careful = false): void {
    this.on = on;
    this.careful = careful && !on;
    this.owed = 0;
    this.nagged = false;
    this.modified = new Set();
    this.erased = new Set();
  }

  nextKey(): string {
    return `d-${++this.seq}`;
  }

  questionSkipped(n: number): void {
    this.owed += n;
  }

  recorded(): void {
    if (this.owed > 0) this.owed--;
  }

  /** The turn ends with questions answered by Claude itself but not reported: held back once. */
  stopReason(): string | undefined {
    if (this.owed === 0 || this.nagged) return undefined;
    this.nagged = true;
    return `You decided ${this.owed} question(s) yourself in this turn without reporting them: call record_decision for each, then finish your reply.`;
  }

  /**
   * After a successful call: existing objects changed / erased in the turn, over the number that is normally confirmed.
   * Sent again with every later call; the palette keeps the latest numbers (same key).
   */
  noteChange(tool: string, params: Record<string, unknown>, result: unknown, created: ReadonlySet<string>): AutoDecisionMessage | undefined {
    if (!this.on) return undefined;
    let grew = false;
    for (const [t, p] of doneCalls(tool, params, result)) {
      // an object this same call created (batch: drawn, then changed) is not an existing one
      const own = new Set(createdHandles(tool, params, result));
      for (const h of affectedHandles(t, p)) {
        if (created.has(h) || own.has(h) || (t !== 'erase_entities' && (this.erased.has(h) || this.modified.has(h))) || (t === 'erase_entities' && this.erased.has(h))) continue;
        grew = true;
        if (t === 'erase_entities') {
          this.modified.delete(h);
          this.erased.add(h);
        } else this.modified.add(h);
      }
    }
    if (!grew || this.modified.size + this.erased.size <= CONFIRM_THRESHOLD) return undefined;
    const parts = [this.erased.size ? `xóa ${this.erased.size}` : '', this.modified.size ? `sửa ${this.modified.size}` : ''].filter(Boolean).join(', ');
    const handles = [...this.modified].filter((h) => /^[0-9A-F]+$/.test(h)).slice(0, 5000);
    return {
      type: 'auto_decision',
      key: 'bulk',
      problem: `Xóa / sửa trên ${CONFIRM_THRESHOLD} đối tượng có sẵn`,
      choice: `Làm luôn, không hỏi: ${parts} đối tượng`,
      basis: 'auto',
      ...(handles.length ? { handles } : {}),
    };
  }
}

/** The calls that really ran: a batch reports each call's own result. */
function doneCalls(tool: string, params: Record<string, unknown>, result: unknown): Array<[string, Record<string, unknown>]> {
  if (tool !== 'batch_execute' || !Array.isArray(params.calls)) return [[tool, params]];
  const results = (result as { results?: Array<{ ok?: unknown }> } | undefined)?.results;
  return (params.calls as Array<{ tool?: unknown; params?: unknown }>)
    .filter((c, i) => c && typeof c.tool === 'string' && (!Array.isArray(results) || results[i]?.ok !== false))
    .map((c) => [c.tool as string, (c.params as Record<string, unknown>) ?? {}]);
}

/** A confirmation about output outside the drawing (print / PDF / save): still asked in "Tự động làm". */
export function leavesDrawing(text: string, handles?: string[]): boolean {
  return !handles?.length && /^\s*in\s|\bpdf\b|\bplot\b|(?:^|\s)in (?:ấn|ra)(?=\s|$)|(?:^|\s)xuất(?=\s|$)|(?:^|\s)lưu(?=\s|$)|(?:^|\s)ghi (?:ra |đè )?file/iu.test(text.normalize('NFC'));
}
