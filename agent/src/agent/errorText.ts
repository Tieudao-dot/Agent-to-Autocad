/**
 * Errors shown to the user are in Vietnamese (FB-11). SDK / Node / API messages are English: the original goes to
 * the log only, the user gets what it means and what to do.
 */
const VIETNAMESE = /[àáảãạăằắẳẵặâầấẩẫậèéẻẽẹêềếểễệìíỉĩịòóỏõọôồốổỗộơờớởỡợùúủũụưừứửữựỳýỷỹỵđ]/i;

const KNOWN: Array<[RegExp, string]> = [
  [/fallback model cannot be the same/i, 'model dự phòng đang trùng model chính. Chọn model khác trong ⚙ rồi gửi lại'],
  [/model.{0,60}(not found|not available|does not exist|may not exist|not supported|no access)|invalid model/i, 'model đang chọn không dùng được với tài khoản này. Chọn model khác trong ⚙'],
  [/invalid api key|authentication|unauthori[sz]ed|\b401\b|not logged in|please run \/login|oauth/i, 'chưa đăng nhập hoặc phiên đăng nhập đã hết hạn. Đăng nhập lại trong ⚙ ▸ Tài khoản AI'],
  [/credit balance|billing|payment|\b402\b/i, 'tài khoản Claude có vấn đề thanh toán hoặc hết hạn mức'],
  [/rate.?limit|usage limit|too many requests|\b429\b/i, 'đã chạm giới hạn sử dụng. Đợi một lúc rồi thử lại'],
  [/overloaded|\b529\b/i, 'máy chủ Claude đang quá tải. Thử lại sau ít phút'],
  [/prompt is too long|context.{0,20}(window|length|limit)|too many tokens/i, 'đoạn chat quá dài. Bấm Nén ngay hoặc mở đoạn chat mới'],
  [/request.{0,20}too large|\b413\b|image.{0,40}(exceed|too large)/i, 'tin nhắn quá nặng. Bớt ảnh hoặc file đính kèm rồi gửi lại'],
  [/ENOTFOUND|EAI_AGAIN|ECONNREFUSED|ECONNRESET|ETIMEDOUT|EPIPE|network|offline|fetch failed|connection error|socket hang up/i, 'không kết nối được tới máy chủ Claude. Kiểm tra mạng rồi thử lại'],
  [/certificate|self.signed|UNABLE_TO_/i, 'kết nối an toàn bị chặn (thường do tường lửa hoặc phần mềm diệt virus của công ty)'],
  [/timed? ?out|aborted|abort/i, 'quá thời gian chờ. Thử lại'],
  [/ENOENT|executable not found|native binary not found/i, 'thiếu file chương trình của trợ lý. Cài lại ClaudeCAD'],
  [/EACCES|EPERM|permission denied/i, 'Windows không cho chạy hoặc đọc file của trợ lý (kiểm tra phần mềm diệt virus)'],
  [/exited with code|terminated by signal|process.{0,20}exit/i, 'tiến trình trợ lý dừng đột ngột. Gửi lại yêu cầu'],
  [/\b5\d\d\b|internal server error|api error/i, 'máy chủ Claude gặp lỗi tạm thời. Thử lại sau ít phút'],
];

/** Short Vietnamese reason, usable after "Phiên Claude bị lỗi: ". */
export function viError(err: unknown, log?: (m: string) => void): string {
  const text = (err instanceof Error ? err.message : typeof err === 'string' ? err : String(err ?? '')).trim();
  if (VIETNAMESE.test(text)) return text;
  if (text) log?.(`shown to the user in Vietnamese: ${text.slice(0, 500)}`);
  for (const [rx, vi] of KNOWN) if (rx.test(text)) return vi;
  return 'lỗi ngoài dự tính. Thử lại; nếu lặp lại, bấm ⚙ ▸ Gửi báo cáo lỗi';
}
