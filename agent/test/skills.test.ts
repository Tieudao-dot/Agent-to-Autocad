/**
 * The bundled sample skills must follow the Agent Skills format and only mention
 * tools that exist, otherwise Claude would be told to call tools it does not have.
 */
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { describe, it } from 'node:test';
import { fileURLToPath } from 'node:url';
import { SNAP_KINDS } from '../src/tools/common.js';
import { buildTools } from '../src/tools/index.js';

const here = path.dirname(fileURLToPath(import.meta.url));
const skillsDir = path.resolve(here, '..', '..', '..', 'skills');
const toolNames = new Set(buildTools({ call: async () => ({ id: '', ok: true, result: {} }), status: () => {} }).map((t) => t.name));
const TOOL_PREFIX = /^(draw|add|create|list|set|get|insert|define|find|measure|count|move|copy|rotate|scale|mirror|offset|array|fillet|chamfer|explode|join|erase|edit|zoom|regen|save|purge|undo|batch|trim|extend|verify|capture|overkill|match|divide|combine|import)_[a-z0-9_]+$/;

function frontmatter(md: string): Record<string, string> {
  const m = /^---\r?\n([\s\S]*?)\r?\n---/.exec(md);
  assert.ok(m, 'missing YAML frontmatter');
  const out: Record<string, string> = {};
  for (const line of m[1]!.split(/\r?\n/)) {
    const kv = /^([a-z_-]+):\s*(.*)$/.exec(line);
    if (kv) out[kv[1]!] = kv[2]!.trim();
  }
  return out;
}

/** Sample skills that draw (spec §8) and the read-only sample (drawing structure check, Default since 07/12). */
const DRAWING_SKILLS = ['ve-kien-truc', 've-mep', 've-ha-tang'];
/** "Test lại" skills (16/12): re-check a finished task against the drawing skill of the same chat; read-only too. */
const RETEST_SKILLS: Record<string, string> = { 'test-ve-kien-truc': 've-kien-truc', 'test-ve-mep': 've-mep', 'test-ve-ha-tang': 've-ha-tang' };
const READ_ONLY_SKILLS = ['kiem-tra-cau-truc-ban-ve', ...Object.keys(RETEST_SKILLS)];

/** Order-of-work skill (docs/ke-hoach-ve-shop.md): holds no figures of its own, so it has no layer table or gap threshold. */
const WORKFLOW_SKILLS = ['quy-trinh-shop'];

const skills = fs.readdirSync(skillsDir, { withFileTypes: true }).filter((d) => d.isDirectory()).map((d) => d.name);

describe('sample skills', () => {
  it('ships the three drawing skills of spec §8 and the read-only drawing check', () => {
    for (const s of [...DRAWING_SKILLS, ...READ_ONLY_SKILLS]) assert.ok(skills.includes(s), s);
  });

  it('the drawing check only reads: it names no tool that changes the drawing', () => {
    for (const name of READ_ONLY_SKILLS) {
      const md = fs.readFileSync(path.join(skillsDir, name, 'SKILL.md'), 'utf8').replace(/\r\n/g, '\n'); // checked out with CRLF on Windows
      assert.match(md, /Chỉ đọc, không sửa/, name);
      const named = [...md.matchAll(/`([a-z0-9_]+)`/g)].map((m) => m[1]!).filter((t) => toolNames.has(t));
      const writes = named.filter((t) => /^(draw|add|create|set|insert|define|move|copy|rotate|scale|mirror|offset|array|fillet|chamfer|explode|join|erase|edit|save|purge)_/.test(t));
      assert.deepEqual(writes, [], name);
    }
  });

  it('each "test lại" skill needs its drawing skill, checks given handles and must report to the chat', () => {
    for (const [name, drawing] of Object.entries(RETEST_SKILLS)) {
      const md = fs.readFileSync(path.join(skillsDir, name, 'SKILL.md'), 'utf8').replace(/\r\n/g, '\n'); // checked out with CRLF on Windows
      assert.match(md, new RegExp('Cần skill `' + drawing + '` \\*\\*đang bật cùng đoạn chat'), name);
      assert.match(md, /`verify_drawing` với `handles`/, name);
      assert.match(md, /không bao giờ bị tự sửa/, name);
      assert.match(md, /## Bước 4: Báo cáo về khung chat \(bắt buộc\)/, name);
      assert.match(md, /\*\*Các phần đã test\*\*/, name);
      assert.match(md, /chưa được đồng ý thì không tự sửa gì/, name);
    }
  });

  it('the shop workflow skill has every step and no figures of its own', () => {
    for (const name of WORKFLOW_SKILLS) {
      const md = fs.readFileSync(path.join(skillsDir, name, 'SKILL.md'), 'utf8').replace(/\r\n/g, '\n'); // checked out with CRLF on Windows
      for (const step of ['Đọc bản mẫu', 'Chốt chuẩn', 'Lập danh sách tờ', 'Vẽ và dựng tờ', 'Tự kiểm', 'In', 'Sửa theo góp ý']) assert.match(md, new RegExp('^## Bước \\d: ' + step + '$', 'm'), step);
      for (const tool of ['folder_cad_profile', 'folder_cad_standard', 'verify_drawing', 'capture_view', 'plot_pdf']) assert.ok(md.includes('`' + tool + '`'), tool);
      assert.doesNotMatch(md, /\b\d+([.,]\d+)?\s*mm\b/, 'no hard-coded sizes');
      assert.doesNotMatch(md, /\b1:(?!1\b)\d+/, 'no hard-coded scale');
      assert.doesNotMatch(md, /^\|/m, 'no table that the plugin would read as a standard');
    }
  });

  for (const name of skills) {
    describe(name, () => {
      const md = fs.readFileSync(path.join(skillsDir, name, 'SKILL.md'), 'utf8').replace(/\r\n/g, '\n'); // checked out with CRLF on Windows

      it('has valid frontmatter (name = folder, description <= 1024 chars)', () => {
        const fm = frontmatter(md);
        assert.equal(fm.name, name);
        assert.match(fm.name!, /^[a-z0-9-]{1,64}$/);
        assert.ok(fm.description && fm.description.length >= 100 && fm.description.length <= 1024, `description length ${fm.description?.length}`);
      });

      it('has the mandatory "Quy trình chuẩn bị" section calling get_drawing_info + list_layers (drawing skills)', (t) => {
        if ([...READ_ONLY_SKILLS, ...WORKFLOW_SKILLS].includes(name)) return t.skip('read-only skill: starts with its own overview step');
        const idx = md.indexOf('Quy trình chuẩn bị');
        assert.ok(idx > 0);
        const section = md.slice(idx, idx + 1500);
        assert.match(section, /get_drawing_info/);
        assert.match(section, /list_layers/);
      });

      it('only references tools that exist', () => {
        const mentioned = new Set<string>();
        for (const m of md.matchAll(/`([a-z0-9_]+)`/g)) if (TOOL_PREFIX.test(m[1]!)) mentioned.add(m[1]!);
        for (const m of md.matchAll(/"tool":\s*"([a-z0-9_]+)"/g)) mentioned.add(m[1]!);
        const unknown = [...mentioned].filter((t) => !toolNames.has(t));
        assert.deepEqual(unknown, []);
      });

      it('JSON examples are valid JSON', () => {
        for (const m of md.matchAll(/```json\n([\s\S]*?)```/g)) assert.doesNotThrow(() => JSON.parse(m[1]!), m[1]!.slice(0, 80));
      });

      it('snap references in the examples use real snap kinds', () => {
        for (const m of md.matchAll(/"snap":\s*"([a-z]+)"/g)) assert.ok((SNAP_KINDS as readonly string[]).includes(m[1]!), m[1]);
      });

      it('the self-check section runs verify_drawing and states the gap threshold', (t) => {
        if ([...READ_ONLY_SKILLS, ...WORKFLOW_SKILLS].includes(name)) return t.skip('read-only skill: draws nothing, no self-check / layer table');
        const idx = md.indexOf('Kiểm tra trước khi báo xong');
        assert.ok(idx > 0, 'missing "Kiểm tra trước khi báo xong"');
        const section = md.slice(idx, md.indexOf('\n## ', idx + 10));
        assert.match(section, /verify_drawing/);
        assert.match(section, /"expect"/);
        assert.match(section, /^Ngưỡng khe hở: \d+(?:[.,]\d+)? mm$/m);
      });

      it('the layer table keeps the machine-readable format', (t) => {
        if ([...READ_ONLY_SKILLS, ...WORKFLOW_SKILLS].includes(name)) return t.skip('read-only skill: draws nothing, no self-check / layer table');
        const idx = md.indexOf('Bảng layer chuẩn');
        assert.ok(idx > 0, 'missing "Bảng layer chuẩn"');
        const lines = md.slice(idx).split('\n');
        const start = lines.findIndex((l) => l.startsWith('|'));
        const end = lines.findIndex((l, i) => i > start && !l.startsWith('|'));
        const table = lines.slice(start, end);
        assert.match(table[0]!, /^\| Layer \| Nội dung \| Màu[^|]*\| Linetype \| Lineweight[^|]*\|$/);
        const rows = table.slice(2);
        assert.ok(rows.length >= 5);
        for (const r of rows) assert.match(r, /^\| `[^`]+` \| [^|]+ \| \d{1,3}\b[^|]* \| [A-Z0-9_]+ \| \d+(\.\d+)? \|$/, r);
      });
    });
  }
});
