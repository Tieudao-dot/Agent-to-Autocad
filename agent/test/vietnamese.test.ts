/**
 * FB-11: mọi chữ người dùng thấy là tiếng Việt. Quét mã nguồn: câu nằm ở chỗ hiển thị (nút, tooltip, thông báo, lỗi lệnh) mà
 * không có dấu tiếng Việt và có từ hai từ tiếng Anh thông dụng trở lên thì đỏ.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { viError } from '../src/agent/errorText.js';

const repo = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..', '..', '..');
const VN = /[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]/i;
const SHOWN = /AddNote\(|AddErrorCard\(|ShowToast\(|SetToolStatus\(|MessageBox\.Show\(|WriteMessage\(|ToolException(?:\.\w+)?\(|FolderException\(|SmallButton\(|MutedText\(|\b(?:ToolTip|Content|Header|Title|Text|Detail) = /;
const ENGLISH = /\b(?:the|is|are|was|not|must|cannot|does|and|with|for|from|this|that|has|have|no|failed|error|already|please|use|give|needs?|only|of|to|be|exist|missing|unknown|open|save|close|cancel|update)\b/gi;
/** Lời báo cho AI, người dùng không thấy (mục Thao tác thay bằng câu tiếng Việt theo mã lỗi). */
const ALLOWED = [/^The (?:user|turn) /];

function scan(text: string): string[] {
  const bad: string[] = [];
  text.split('\n').forEach((line, i) => {
    const t = line.trim();
    if (t.startsWith('//') || t.startsWith('*') || !SHOWN.test(line)) return;
    const shown = line.replace(/Logger\.\w+\([^;]*;/g, '');
    for (const m of shown.matchAll(/"((?:[^"\\]|\\.)*)"/g)) {
      const s = m[1]!.replace(/\{[^{}]*\}/g, ' ').replace(/'[^']*'|\\"[^"]*\\"/g, ' ');
      if (VN.test(shown.slice(SHOWN.exec(shown)?.index ?? 0)) || ALLOWED.some((r) => r.test(s))) continue;
      if ((s.match(ENGLISH) ?? []).length >= 2) bad.push(`${i + 1}: ${m[1]!.slice(0, 120)}`);
    }
  });
  return bad;
}

function cs(dir: string): string[] {
  return fs.readdirSync(dir, { withFileTypes: true }).flatMap((e) => {
    const p = path.join(dir, e.name);
    if (e.isDirectory()) return /^(obj|bin)$/.test(e.name) ? [] : cs(p);
    return e.name.endsWith('.cs') ? [p] : [];
  });
}

describe('mọi chữ người dùng thấy là tiếng Việt', () => {
  it('plugin không có câu hiển thị tiếng Anh', () => {
    const bad = cs(path.join(repo, 'plugin', 'ClaudeCAD.Plugin')).flatMap((f) => scan(fs.readFileSync(f, 'utf8')).map((b) => `${path.basename(f)}:${b}`));
    assert.deepEqual(bad, []);
  });

  it('bộ quét bắt được câu tiếng Anh, bỏ qua câu tiếng Việt, tên lệnh và log', () => {
    assert.equal(scan('Ui.AddNote("The file is not open");').length, 1);
    assert.equal(scan('throw ToolException.Invalid($"draw_line: {x} must not be 0");').length, 1);
    assert.deepEqual(scan('Ui.AddNote("Không mở được: file is not open");\nLogger.Warn("this is not shown to the user");\nvar b = new Button { Content = "Copy" };'), []);
  });

  it('lỗi phiên Claude luôn thành tiếng Việt, câu gốc vào log', () => {
    const logs: string[] = [];
    assert.match(viError(new Error('Fallback model cannot be the same as the main model'), (m) => logs.push(m)), /model dự phòng/);
    assert.match(logs[0]!, /Fallback model/);
    assert.match(viError(new Error('getaddrinfo ENOTFOUND api.anthropic.com')), /mạng/);
    assert.match(viError('API Error: 529 overloaded_error'), /quá tải/);
    assert.match(viError('There is an issue with the selected model (x). It may not exist or you may not have access to it.'), /[đơ]/);
    for (const x of [new Error('weird thing'), '', undefined, null, 42]) assert.match(viError(x), VN);
    assert.equal(viError(new Error('Đã có sẵn câu tiếng Việt')), 'Đã có sẵn câu tiếng Việt');
  });
});
