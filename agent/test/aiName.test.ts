/**
 * Cách gọi phía AI trong khung chat là "CAD" (21/12/2026). Chặn lùi: không chuỗi hiển thị nào trong plugin
 * (plugin/ClaudeCAD.Plugin) hay trợ lý (agent/src, trừ công cụ đo dev/) gọi AI là "Claude", ngoài các chỗ nói về dịch vụ
 * thật (tài khoản, đăng nhập, gói, hạn mức, máy chủ, phiên / tiến trình, model, dữ liệu gửi tới Claude) và tên sản phẩm
 * ClaudeCAD / Claude Code / claude.ai.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { SYSTEM_PROMPT } from '../src/agent/systemPrompt.js';

const here = path.dirname(fileURLToPath(import.meta.url));
const repo = path.resolve(here, '..', '..', '..');

const LITERAL = /(\$?@?"(?:[^"\\]|\\.)*")|('(?:[^'\\]|\\.)*')|(`(?:[^`\\]|\\.)*`)/g;
const NAME = /Claude(?!CAD|\.ai| Code|Auth|Code|\\|\/|_|-)/g;
/** Chữ ngay trước "Claude" khi nói về dịch vụ thật (giữ tên). */
const KEEP_BEFORE = /(tài khoản|Tài khoản|đăng nhập|Đăng nhập|Gói|gói|sử dụng|Phiên|phiên|Model|Máy chủ|máy chủ|Tiến trình|Lỗi từ|cấu hình cho|tới) $/;
const KEEP_AFTER = /^( Pro| trả về lỗi API| login| gặp lỗi không rõ)/;

function files(dir: string, ext: string, skip: (p: string) => boolean): string[] {
  const out: string[] = [];
  for (const e of fs.readdirSync(dir, { withFileTypes: true })) {
    const p = path.join(dir, e.name);
    if (skip(p)) continue;
    if (e.isDirectory()) out.push(...files(p, ext, skip));
    else if (e.name.endsWith(ext) && !e.name.endsWith('.d.ts')) out.push(p);
  }
  return out;
}

function offenders(file: string): string[] {
  const bad: string[] = [];
  fs.readFileSync(file, 'utf8').split('\n').forEach((line, i) => {
    const t = line.trim();
    if (t.startsWith('//') || t.startsWith('*') || t.startsWith('/*')) return;
    for (const m of line.matchAll(LITERAL)) {
      const lit = m[0];
      for (const n of lit.matchAll(NAME)) {
        const before = lit.slice(0, n.index);
        const after = lit.slice((n.index ?? 0) + n[0].length);
        if (!KEEP_BEFORE.test(before) && !KEEP_AFTER.test(after)) bad.push(`${path.relative(repo, file)}:${i + 1}: ${lit.slice(0, 120)}`);
      }
    }
  });
  return bad;
}

describe('cách gọi phía AI là "CAD"', () => {
  it('không chuỗi hiển thị nào của plugin gọi AI là "Claude"', () => {
    const dir = path.join(repo, 'plugin', 'ClaudeCAD.Plugin');
    const skip = (p: string) => /[\\/](obj|bin)$/.test(p);
    const bad = files(dir, '.cs', skip).flatMap(offenders);
    assert.deepEqual(bad, []);
  });

  it('không chuỗi hiển thị nào của trợ lý gọi AI là "Claude" (trừ công cụ đo dev/)', () => {
    const dir = path.join(repo, 'agent', 'src');
    const skip = (p: string) => /[\\/]dev$/.test(p);
    const bad = files(dir, '.ts', skip).filter((f) => !f.endsWith('systemPrompt.ts')).flatMap(offenders);
    assert.deepEqual(bad, []);
  });

  it('câu dặn AI: tự gọi mình là CAD, vẫn trả lời thật khi được hỏi chạy trên nền gì', () => {
    assert.match(SYSTEM_PROMPT, /the assistant is called "CAD"/);
    assert.match(SYSTEM_PROMPT, /never "Claude"/);
    assert.match(SYSTEM_PROMPT, /answer truthfully: it runs on Claude by Anthropic/);
  });

  it('bộ dò bắt được chuỗi gọi AI là Claude và bỏ qua tên dịch vụ', () => {
    const tmp = path.join(fs.mkdtempSync(path.join(fs.realpathSync(path.resolve(here)), 'ainame-')), 'x.cs');
    fs.writeFileSync(tmp, [
      'var a = "Nhờ Claude sửa";',
      'var b = "Đăng nhập Claude";',
      'var c = "ClaudeCAD · Claude Code · claude.ai";',
      '// "Claude" trong chú thích không tính',
    ].join('\n'));
    try {
      const bad = offenders(tmp);
      assert.equal(bad.length, 1);
      assert.match(bad[0], /Nhờ Claude sửa/);
    } finally { fs.rmSync(path.dirname(tmp), { recursive: true, force: true }); }
  });
});
