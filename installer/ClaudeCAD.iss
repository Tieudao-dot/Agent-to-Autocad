; Inno Setup script: builds ClaudeCAD-Setup-<version>.exe from bundle\out\ClaudeCAD.bundle.
; Build on Windows:  "C:\Program Files (x86)\Inno Setup 6\ISCC.exe" /DAppVersion=0.9.18.1 installer\ClaudeCAD.iss
; (CI does this in .github/workflows/build.yml.)

#ifndef AppVersion
  #define AppVersion "0.9.18.1"
#endif
#define BundleDir "..\bundle\out\ClaudeCAD.bundle"
; one installer for AutoCAD 2022-2027: refuse to build it without all three plugin builds
#if !FileExists(AddBackslash(SourcePath) + BundleDir + "\Contents\ClaudeCAD.Plugin.dll")
  #error ClaudeCAD.bundle has no AutoCAD 2022-2024 build (Contents\ClaudeCAD.Plugin.dll)
#endif
#if !FileExists(AddBackslash(SourcePath) + BundleDir + "\Contents\2025\ClaudeCAD.Plugin.dll")
  #error ClaudeCAD.bundle has no AutoCAD 2025-2026 build (Contents\2025\ClaudeCAD.Plugin.dll)
#endif
#if !FileExists(AddBackslash(SourcePath) + BundleDir + "\Contents\2027\ClaudeCAD.Plugin.dll")
  #error ClaudeCAD.bundle has no AutoCAD 2027 build (Contents\2027\ClaudeCAD.Plugin.dll)
#endif
; activation service url + owner contact (make-bundle writes it from activation/activation.json)
#if FileExists(AddBackslash(SourcePath) + "..\bundle\out\activation.iss")
  #include "..\bundle\out\activation.iss"
#endif
#ifndef ActivationUrl
  #define ActivationUrl ""
#endif
#ifndef ActivationContact
  #define ActivationContact "Liên hệ Zalo owner: 0344644415"
#endif
; the contact text goes into Pascal string literals: double any '
#define ContactPas StringChange(ActivationContact, "'", "''")

[Setup]
AppId={{8D3C1A52-6E4B-4F0A-9C27-3B5E7A1D9F40}
AppName=ClaudeCAD
AppVersion={#AppVersion}
AppPublisher=ClaudeCAD
DefaultDirName={userappdata}\Autodesk\ApplicationPlugins\ClaudeCAD.bundle
DisableDirPage=yes
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\bundle\out
; fixed name: https://github.com/<owner>/<repo>/releases/latest/download/ClaudeCAD-Setup.exe always points to the newest release
OutputBaseFilename=ClaudeCAD-Setup
Compression=lzma2/max
SolidCompression=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
; always write %TEMP%\Setup Log yyyy-mm-dd #nnn.txt — "Gửi báo cáo lỗi" in the palette attaches it
SetupLogging=yes
UninstallDisplayName=ClaudeCAD cho AutoCAD

[Languages]
; Vietnamese only (own translation, installer\Vietnamese.isl): every page, button and box of Setup and of the uninstaller
Name: "vietnamese"; MessagesFile: "Vietnamese.isl"

[Files]
; program files are replaced on upgrade
Source: "{#BundleDir}\*"; DestDir: "{app}"; Excludes: "Contents\skills\*"; Flags: recursesubdirs createallsubdirs ignoreversion
; skills: never overwrite files the user may have edited. Newer sample skills reach an existing install through
; Contents\skills-mau (a program file, copied by the line above): the plugin replaces a sample the user never edited.
Source: "{#BundleDir}\Contents\skills\*"; DestDir: "{app}\Contents\skills"; Flags: recursesubdirs createallsubdirs onlyifdoesntexist uninsneveruninstall
; helper used before copying (which AutoCAD blocks an upgrade, closing it on request); never installed
Source: "acad-check.ps1"; Flags: dontcopy

#define ClaudeExe "{app}\Contents\agent\node_modules\@anthropic-ai\claude-agent-sdk-win32-x64\claude.exe"

[Run]
; Sign in now (no AutoCAD needed): the Claude Code bundled with the plugin opens the browser; the user only
; confirms. runasoriginaluser: the credentials must land in the profile of the person using the PC, not of an
; admin account typed into UAC. skipifsilent: /VERYSILENT installs never open a browser. Hidden when signed in.
Filename: "{#ClaudeExe}"; Parameters: "auth login --claudeai"; Description: "Đăng nhập Claude ngay (trình duyệt mở ra, bấm đồng ý một lần — không cần mở AutoCAD)"; Flags: postinstall runasoriginaluser skipifsilent nowait; Check: NeedsLogin

[Messages]
FinishedLabel=ClaudeCAD đã được cài.%n%nĐể dùng ngay: giữ ô "Đăng nhập Claude ngay" rồi bấm Hoàn tất — trình duyệt mở trang cấp quyền, bạn bấm đồng ý bằng tài khoản Claude Pro/Max (một cửa sổ đen hiện lên trong lúc đăng nhập và tự đóng khi xong). Sau đó mở AutoCAD 2022–2027 là dùng được.%n%nNếu bỏ qua bước này, lần đầu mở AutoCAD plugin sẽ tự mở trang đăng nhập.

[Code]
#if FileExists(AddBackslash(SourcePath) + BundleDir + "\Contents\node\node.exe")
  #define BundledNode
#endif

{ AutoCAD stops asking "load this plugin?" when its folder is in TRUSTEDPATHS (per release / product / profile). }
procedure AddTrustedPath(const Key, Entry: String);
var
  Cur: String;
begin
  if not RegKeyExists(HKCU, Key) then exit;
  if not RegQueryStringValue(HKCU, Key, 'TRUSTEDPATHS', Cur) then Cur := '';
  if Pos(Lowercase(Entry), Lowercase(Cur)) > 0 then exit;
  if Cur = '' then Cur := Entry
  else
  begin
    if Cur[Length(Cur)] <> ';' then Cur := Cur + ';';
    Cur := Cur + Entry;
  end;
  RegWriteStringValue(HKCU, Key, 'TRUSTEDPATHS', Cur);
end;

procedure TrustBundle();
var
  Releases, Products, Profiles: TArrayOfString;
  i, j, k: Integer;
  Base, Rel, Entry: String;
begin
  Entry := ExpandConstant('{app}\Contents\...');
  Base := 'Software\Autodesk\AutoCAD';
  if not RegGetSubkeyNames(HKCU, Base, Releases) then exit;
  for i := 0 to GetArrayLength(Releases) - 1 do
  begin
    Rel := Releases[i];
    { R24 = 2022-2024, R25 = 2025-2026, R26 = 2027 (the releases PackageContents.xml loads in) }
    if (Copy(Rel, 1, 3) = 'R24') or (Copy(Rel, 1, 3) = 'R25') or (Copy(Rel, 1, 3) = 'R26') then
      if RegGetSubkeyNames(HKCU, Base + '\' + Rel, Products) then
        for j := 0 to GetArrayLength(Products) - 1 do
          if RegGetSubkeyNames(HKCU, Base + '\' + Rel + '\' + Products[j] + '\Profiles', Profiles) then
            for k := 0 to GetArrayLength(Profiles) - 1 do
              AddTrustedPath(Base + '\' + Rel + '\' + Products[j] + '\Profiles\' + Profiles[k] + '\Variables', Entry);
  end;
end;

{ True when this Windows user is not signed in to Claude yet (no API key, "claude auth status" says loggedIn false). }
var
  LoginChecked, LoginNeeded: Boolean;

function NeedsLogin(): Boolean;
var
  ResultCode, i: Integer;
  TmpFile, DoneFile, Exe: String;
  Text: AnsiString;
begin
  { evaluated several times while the finish page is shown: run "claude auth status" only once }
  if LoginChecked then begin Result := LoginNeeded; exit; end;
  LoginChecked := True;
  LoginNeeded := False;
  Result := False;
  if GetEnv('ANTHROPIC_API_KEY') <> '' then exit;
  Exe := ExpandConstant('{#ClaudeExe}');
  if not FileExists(Exe) then exit;
  Result := True;
  TmpFile := ExpandConstant('{tmp}\authstatus.json');
  DoneFile := ExpandConstant('{tmp}\authstatus.done');
  { at most ~15 s: a "claude auth status" that hangs must not freeze the finish page (then the box is shown) }
  if ExecAsOriginalUser(ExpandConstant('{cmd}'), '/C ""' + Exe + '" auth status --json > "' + TmpFile + '" 2>&1 & echo done> "' + DoneFile + '""', '', SW_HIDE, ewNoWait, ResultCode) then
  begin
    for i := 1 to 30 do
    begin
      if FileExists(DoneFile) then break;
      Sleep(500);
    end;
    if FileExists(DoneFile) and LoadStringFromFile(TmpFile, Text) then
      if Pos('"loggedIn": true', String(Text)) > 0 then Result := False;
    if not FileExists(DoneFile) then Log('sign-in check: no answer within 15 s, the box is shown');
  end;
  LoginNeeded := Result;
end;

function NodeMajor(): Integer;
var
  ResultCode: Integer;
  TmpFile, Line: String;
  Lines: TArrayOfString;
begin
  Result := -1;
  TmpFile := ExpandConstant('{tmp}\nodever.txt');
  if Exec(ExpandConstant('{cmd}'), '/C node --version > "' + TmpFile + '" 2>&1', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
    if LoadStringsFromFile(TmpFile, Lines) and (GetArrayLength(Lines) > 0) then
    begin
      Line := Trim(Lines[0]);
      if (Length(Line) > 1) and (Line[1] = 'v') then
        Result := StrToIntDef(Copy(Line, 2, Pos('.', Line) - 2), -1);
    end;
end;

{ AutoCAD releases installed on this machine, from HKLM\SOFTWARE\Autodesk\AutoCAD\R<major>.<minor>\ACAD-xxxx:yyy
  (AutoCAD and its verticals; AutoCAD LT has its own key and cannot run .NET plugins). Supported = the releases
  bundle\PackageContents.xml loads in: R24.1-R24.3 (2022-2024), R25.0-R25.1 (2025-2026), R26.0 (2027). }
function IsSupportedRelease(const Rel: String): Boolean;
begin
  Result := (Rel = 'R24.1') or (Rel = 'R24.2') or (Rel = 'R24.3') or (Rel = 'R25.0') or (Rel = 'R25.1') or (Rel = 'R26.0');
end;

{ R26.1 / R27.0 ... : newer than the last release this build declares }
function IsNewerRelease(const Rel: String): Boolean;
var
  Dot, Major, Minor: Integer;
begin
  Result := False;
  if (Length(Rel) < 4) or (Rel[1] <> 'R') then exit;
  Dot := Pos('.', Rel);
  if Dot = 0 then exit;
  Major := StrToIntDef(Copy(Rel, 2, Dot - 2), -1);
  Minor := StrToIntDef(Copy(Rel, Dot + 1, 3), -1);
  Result := (Major > 26) or ((Major = 26) and (Minor > 0));
end;

function AcadReleaseInstalled(const Rel: String): Boolean;
var
  Products: TArrayOfString;
  i: Integer;
  Loc: String;
begin
  Result := False;
  if not RegGetSubkeyNames(HKLM64, 'SOFTWARE\Autodesk\AutoCAD\' + Rel, Products) then exit;
  for i := 0 to GetArrayLength(Products) - 1 do
    if RegQueryStringValue(HKLM64, 'SOFTWARE\Autodesk\AutoCAD\' + Rel + '\' + Products[i], 'AcadLocation', Loc) and DirExists(Loc) then
    begin
      Result := True;
      exit;
    end;
end;

{ Setup continues either way (AutoCAD may be installed later); the user only learns why ClaudeCAD would not load. }
function CheckAutoCAD(): Boolean;
var
  Releases: TArrayOfString;
  i: Integer;
  Supported, Newer: String;
begin
  Result := True;
  Supported := '';
  Newer := '';
  if RegGetSubkeyNames(HKLM64, 'SOFTWARE\Autodesk\AutoCAD', Releases) then
    for i := 0 to GetArrayLength(Releases) - 1 do
      if AcadReleaseInstalled(Releases[i]) then
      begin
        if IsSupportedRelease(Releases[i]) then Supported := Supported + ' ' + Releases[i]
        else if IsNewerRelease(Releases[i]) then Newer := Newer + ' ' + Releases[i];
      end;
  Log('AutoCAD releases found: supported [' + Trim(Supported) + '] newer [' + Trim(Newer) + ']');
  if Supported <> '' then exit;
  if Newer <> '' then
    Result := SuppressibleTaskDialogMsgBox('AutoCAD bản mới hơn 2027',
              'Máy này có AutoCAD bản mới hơn 2027 (' + Trim(Newer) + '). ClaudeCAD bản này chỉ chạy trên AutoCAD 2022–2027 nên sẽ không tự nạp vào bản đó.' + #13#10#13#10 +
              'Vẫn cài tiếp?', mbConfirmation, MB_YESNO, ['Cài tiếp', 'Không cài'], 0, IDYES) = IDYES
  else
    Result := SuppressibleTaskDialogMsgBox('Không tìm thấy AutoCAD',
              'Không tìm thấy AutoCAD 2022–2027 bản đầy đủ trên máy này. ClaudeCAD chỉ chạy trên AutoCAD bản đầy đủ (và các bản chuyên ngành như Civil 3D), không chạy trên AutoCAD LT.' + #13#10#13#10 +
              'Vẫn cài tiếp? (Cài AutoCAD sau cũng được, ClaudeCAD tự nạp khi mở AutoCAD.)', mbConfirmation, MB_YESNO, ['Cài tiếp', 'Không cài'], 0, IDYES) = IDYES;
end;

function InitializeSetup(): Boolean;
var
  Major, ErrCode: Integer;
begin
  Result := CheckAutoCAD();
  if not Result then exit;
#ifdef BundledNode
  exit; { Node.js ships with the plugin }
#endif
  Major := NodeMajor();
  if Major < 18 then
  begin
    if TaskDialogMsgBox('Chưa có Node.js',
              'ClaudeCAD cần Node.js bản 18 trở lên, nhưng máy này chưa có.' + #13#10 +
              'Mở trang tải Node.js ngay bây giờ? (Bộ cài vẫn tiếp tục; hãy cài Node.js trước khi dùng ClaudeCAD.)',
              mbConfirmation, MB_YESNO, ['Mở trang tải', 'Để sau'], 0) = IDYES then
      ShellExec('open', 'https://nodejs.org/en/download', '', '', SW_SHOWNORMAL, ewNoWait, ErrCode);
  end;
end;

{ ======================================================================= v0.9.4 activation + device list
  Every machine needs the owner's permission. The key page shows the machine code and the owner's contact, and
  emails the owner (through the owner's Google Apps Script web app) the device name, the Windows user, the
  machine code and the key for it; the machine also lands in the owner's Google Sheet as "Chờ duyệt". Two ways
  forward: the owner sets the row Active (the user installs without a key; the plugin unlocks by itself at the
  next AutoCAD start, or at once with "Kiểm tra lại"), or the owner sends the key by Zalo and the user types it here. A right key returns a signed licence
  (license.txt) plus a signed status (status.txt) in %LocalAppData%\ClaudeCAD — the plugin checks the licence at
  every AutoCAD start and re-asks the owner's Active/Disabled decision there and every ~6 hours.
  Silent installs: /KEY=XXXX-XXXX-XXXX-XXXX. }

var
  KeyPage: TWizardPage;
  AcadWaitPage: TOutputProgressWizardPage;
  KeyEdit, CodeEdit: TNewEdit;
  KeyStatus: TNewStaticText;
  AskButton: TNewButton;
  Machine: String;
  Requested: Boolean;

function LicenseFile(): String;
begin
  Result := ExpandConstant('{localappdata}\ClaudeCAD\license.txt');
end;

{ CC-XXXX-XXXX-XXXX = first 48 bits of SHA-256("ClaudeCAD|" + MachineGuid in lower case) — same as LicenseLogic.MachineCode }
function MachineCode(): String;
var
  Guid, H: String;
begin
  if Machine <> '' then begin Result := Machine; exit; end;
  if not RegQueryStringValue(HKLM64, 'SOFTWARE\Microsoft\Cryptography', 'MachineGuid', Guid) then Guid := '';
  Guid := Trim(Guid);
  if Guid = '' then Guid := GetComputerNameString();
  H := Uppercase(GetSHA256OfString('ClaudeCAD|' + Lowercase(Guid)));
  Machine := 'CC-' + Copy(H, 1, 4) + '-' + Copy(H, 5, 4) + '-' + Copy(H, 9, 4);
  Result := Machine;
end;

{ licence of this machine already saved (reinstall / update): no key page. The signature is checked by the plugin. }
function HasLicense(): Boolean;
var
  Text: AnsiString;
begin
  Result := False;
  { CCL1|machine|date|signature (≈ 380 characters): a truncated / empty file does not hide the key page }
  if LoadStringFromFile(LicenseFile(), Text) then
    Result := (Pos('CCL1|' + MachineCode() + '|', String(Text)) = 1) and (Length(Text) > 100);
end;

{ percent-encoding of the UTF-8 bytes (device / user names may be Vietnamese); Pascal Script has no nested routines }
function Pct(b: Integer): String;
begin
  Result := '%' + Copy('0123456789ABCDEF', (b shr 4) + 1, 1) + Copy('0123456789ABCDEF', (b and 15) + 1, 1);
end;

function UrlEncode(const S: String): String;
var
  i, c: Integer;
begin
  Result := '';
  for i := 1 to Length(S) do
  begin
    c := Ord(S[i]);
    if ((c >= Ord('A')) and (c <= Ord('Z'))) or ((c >= Ord('a')) and (c <= Ord('z'))) or ((c >= Ord('0')) and (c <= Ord('9'))) or (c = Ord('-')) or (c = Ord('_')) or (c = Ord('.')) then
      Result := Result + S[i]
    else if c < $80 then Result := Result + Pct(c)
    else if c < $800 then Result := Result + Pct($C0 or (c shr 6)) + Pct($80 or (c and $3F))
    else Result := Result + Pct($E0 or (c shr 12)) + Pct($80 or ((c shr 6) and $3F)) + Pct($80 or (c and $3F));
  end;
end;

{ GET through WinHTTP (follows Google's redirect to script.googleusercontent.com). Short timeouts: the wizard
  does not repaint while it waits. WinHTTP ignores the Windows (Internet Options) proxy unless told: use it. }
function HttpGetT(const Url: String; Quick: Boolean; var Body: String): Boolean;
var
  Req: Variant;
  ProxyOn: Cardinal;
  Proxy: String;
begin
  Result := False;
  Body := '';
  try
    Req := CreateOleObject('WinHttp.WinHttpRequest.5.1');
    { receive 25 s: a cold Apps Script start + its 5 s lock + sending the email can take well over 12 s.
      Quick (the uninstall note): never hold the uninstaller more than a few seconds }
    if Quick then Req.SetTimeouts(3000, 3000, 3000, 8000)
    else Req.SetTimeouts(5000, 5000, 8000, 25000);
    if RegQueryDWordValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Internet Settings', 'ProxyEnable', ProxyOn) and (ProxyOn <> 0) then
      if RegQueryStringValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Internet Settings', 'ProxyServer', Proxy) and (Trim(Proxy) <> '') then
        Req.SetProxy(2, Trim(Proxy), '<local>');
    Req.Open('GET', Url, False);
    Req.SetRequestHeader('User-Agent', 'ClaudeCAD-Setup/{#AppVersion}');
    Req.Send('');
    Body := Req.ResponseText;
    Result := Req.Status = 200;
    if not Result then Log('activation: HTTP ' + IntToStr(Req.Status));
  except
    Log('activation: request failed: ' + GetExceptionMessage);
  end;
end;

function HttpGet(const Url: String; var Body: String): Boolean;
begin
  Result := HttpGetT(Url, False, Body);
end;

{ "name":"value" from the service's small JSON answers (values never contain quotes) }
function JsonValue(const Json, Name: String): String;
var
  p: Integer;
  Rest: String;
begin
  Result := '';
  p := Pos('"' + Name + '":"', Json);
  if p = 0 then exit;
  Rest := Copy(Json, p + Length(Name) + 4, Length(Json));
  p := Pos('"', Rest);
  if p > 0 then Result := Copy(Rest, 1, p - 1);
end;

function JsonOk(const Json: String): Boolean;
begin
  Result := Pos('"ok":true', Json) > 0;
end;

procedure SetStatus(const Text: String);
begin
  if KeyStatus <> nil then
  begin
    KeyStatus.Caption := Text;
    KeyStatus.Refresh; { the label has its own window: repaint it, not only the wizard }
  end;
  WizardForm.Refresh; { paint now: the request that follows blocks the window for a few seconds }
end;

procedure SendRequest();
var
  Body: String;
begin
  if '{#ActivationUrl}' = '' then
  begin
    SetStatus('Nhắn mã máy ở trên cho chủ plugin để nhận key.');
    exit;
  end;
  SetStatus('Đang gửi yêu cầu kích hoạt cho chủ plugin (có thể mất tới 20 giây, cửa sổ sẽ đứng yên)...');
  if not HttpGet('{#ActivationUrl}?action=request&machine=' + MachineCode() + '&device=' + UrlEncode(GetComputerNameString()) +
                 '&user=' + UrlEncode(GetUserNameString()) + '&from=' + UrlEncode('setup {#AppVersion}'), Body) then
    SetStatus('Không gửi được yêu cầu tự động (máy chưa có mạng?). Nhắn mã máy ở trên cho chủ plugin qua Zalo.')
  else if not JsonOk(Body) then
  begin
    if JsonValue(Body, 'error') <> '' then SetStatus(JsonValue(Body, 'error') + ' Nhắn mã máy ở trên cho chủ plugin qua Zalo.')
    else SetStatus('Máy chủ kích hoạt chưa sẵn sàng. Nhắn mã máy ở trên cho chủ plugin qua Zalo.');
  end
  else
  begin
    Requested := True;
    if Pos('"sent":false', Body) > 0 then
      SetStatus('Yêu cầu của máy này đã được gửi cho chủ plugin trước đó. Dán key vào ô trên, hoặc chờ duyệt rồi bấm Tiếp để cài tiếp.')
    else
      SetStatus('Đã gửi yêu cầu kích hoạt (mã máy + tên thiết bị) cho chủ plugin. Dán key vào ô trên, hoặc chờ duyệt rồi bấm Tiếp để cài tiếp.');
  end;
end;

procedure AskClick(Sender: TObject);
begin
  SendRequest();
end;

procedure CopyClick(Sender: TObject);
var
  ResultCode: Integer;
begin
  if Exec(ExpandConstant('{cmd}'), '/C echo Ma may ClaudeCAD: ' + MachineCode() + ' (' + GetComputerNameString() + ')| clip', '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    SetStatus('Đã sao chép mã máy — dán vào Zalo gửi cho chủ plugin.');
end;

function SaveLicense(const License: String): Boolean;
begin
  ForceDirectories(ExpandConstant('{localappdata}\ClaudeCAD'));
  Result := SaveStringToFile(LicenseFile(), License, False);
end;

{ the signed device status (CCS1|...) that comes with the licence: saved so the plugin starts unlocked }
function SaveStatusLine(const Line: String): Boolean;
begin
  ForceDirectories(ExpandConstant('{localappdata}\ClaudeCAD'));
  Result := SaveStringToFile(ExpandConstant('{localappdata}\ClaudeCAD\status.txt'), Line, False);
end;

{ key → signed licence (online), or an offline activation code pasted as is. Err = why not. }
function Activate(const Input: String; var Err: String): Boolean;
var
  K, Body, Lic, St: String;
  p: Integer;
begin
  Result := False;
  Err := '';
  K := Trim(Input);
  if Pos('CCL1|', K) = 1 then
  begin
    { the no-network pass (CCS1|...) may be pasted together with the licence }
    p := Pos('CCS1|', K);
    if p > 0 then
    begin
      SaveStatusLine(Trim(Copy(K, p, Length(K))));
      K := Trim(Copy(K, 1, p - 1));
    end;
    if Pos('CCL1|' + MachineCode() + '|', K) <> 1 then begin Err := 'Mã kích hoạt offline này của máy khác.'; exit; end;
    Result := SaveLicense(K);
    if not Result then Err := 'Không lưu được giấy phép.';
    exit;
  end;
  StringChangeEx(K, ' ', '', True);
  StringChangeEx(K, '-', '', True);
  K := Uppercase(K);
  if Length(K) <> 16 then begin Err := 'Key gồm 16 ký tự dạng XXXX-XXXX-XXXX-XXXX.'; exit; end;
  if '{#ActivationUrl}' = '' then begin Err := 'Bộ cài này chưa có máy chủ kích hoạt — xin chủ plugin mã kích hoạt offline (dòng dài bắt đầu bằng CCL1|).'; exit; end;
  if not HttpGet('{#ActivationUrl}?action=activate&machine=' + MachineCode() + '&key=' + UrlEncode(K), Body) then
  begin
    Err := 'Không kết nối được máy chủ kích hoạt. Kiểm tra mạng rồi bấm Tiếp lại.';
    exit;
  end;
  Lic := JsonValue(Body, 'license');
  if (not JsonOk(Body)) or (Pos('CCL1|' + MachineCode() + '|', Lic) <> 1) then
  begin
    Err := JsonValue(Body, 'error');
    if Err = '' then Err := 'Key không đúng với máy này.';
    exit;
  end;
  Result := SaveLicense(Lic);
  if not Result then Err := 'Không lưu được giấy phép.';
  { the service marks the machine Active with the key and signs that too }
  St := JsonValue(Body, 'status');
  if Pos('CCS1|' + MachineCode() + '|', St) = 1 then SaveStatusLine(St);
end;

procedure InitializeWizard();
var
  Intro, CodeLabel, KeyLabel: TNewStaticText;
  CopyButton: TNewButton;
begin
  KeyPage := CreateCustomPage(wpWelcome, 'Kích hoạt ClaudeCAD', 'Chủ plugin cấp quyền dùng cho từng máy.');
  AcadWaitPage := CreateOutputProgressPage('Đang chờ AutoCAD đóng', 'ClaudeCAD chỉ cập nhật được khi AutoCAD của tài khoản này đã đóng hẳn.');

  Intro := TNewStaticText.Create(KeyPage);
  Intro.Parent := KeyPage.Surface;
  Intro.WordWrap := True;
  Intro.Width := KeyPage.SurfaceWidth;
  if '{#ActivationUrl}' <> '' then
    Intro.Caption := 'ClaudeCAD chỉ dùng được khi máy này được chủ plugin cho phép. Yêu cầu được gửi tự động;' + #13#10 +
                     '{#ContactPas} để được duyệt nhanh.' + #13#10 +
                     'Có key thì dán vào ô dưới. Chưa có key vẫn bấm Tiếp cài tiếp được — sau khi được duyệt,' + #13#10 +
                     'mở AutoCAD là tự dùng được (hoặc bấm "Kiểm tra lại" trong khung chat Claude).'
  else
    Intro.Caption := 'ClaudeCAD chỉ cài được khi có mã kích hoạt do chủ plugin cấp, riêng cho từng máy.' + #13#10 +
                     '{#ContactPas}, gửi mã máy bên dưới để nhận mã kích hoạt (dòng dài bắt đầu bằng CCL1|).';

  CodeLabel := TNewStaticText.Create(KeyPage);
  CodeLabel.Parent := KeyPage.Surface;
  CodeLabel.Top := Intro.Top + Intro.Height + ScaleY(14);
  CodeLabel.Caption := 'Mã máy (gửi mã này cho chủ plugin):';

  CodeEdit := TNewEdit.Create(KeyPage);
  CodeEdit.Parent := KeyPage.Surface;
  CodeEdit.Top := CodeLabel.Top + CodeLabel.Height + ScaleY(4);
  CodeEdit.Width := ScaleX(170);
  CodeEdit.ReadOnly := True;
  CodeEdit.Text := MachineCode();
  CodeEdit.Font.Style := [fsBold];

  CopyButton := TNewButton.Create(KeyPage);
  CopyButton.Parent := KeyPage.Surface;
  CopyButton.Left := CodeEdit.Left + CodeEdit.Width + ScaleX(8);
  CopyButton.Top := CodeEdit.Top - ScaleY(1);
  CopyButton.Width := ScaleX(90);
  CopyButton.Height := ScaleY(23);
  CopyButton.Caption := 'Sao chép';
  CopyButton.OnClick := @CopyClick;

  AskButton := TNewButton.Create(KeyPage);
  AskButton.Parent := KeyPage.Surface;
  AskButton.Left := CopyButton.Left + CopyButton.Width + ScaleX(6);
  AskButton.Top := CopyButton.Top;
  AskButton.Width := ScaleX(140);
  AskButton.Height := ScaleY(23);
  AskButton.Caption := 'Gửi lại yêu cầu';
  AskButton.OnClick := @AskClick;
  AskButton.Visible := '{#ActivationUrl}' <> ''; { nothing to send to in a build without the activation service }

  KeyLabel := TNewStaticText.Create(KeyPage);
  KeyLabel.Parent := KeyPage.Surface;
  KeyLabel.Top := CodeEdit.Top + CodeEdit.Height + ScaleY(16);
  KeyLabel.Caption := 'Key kích hoạt (XXXX-XXXX-XXXX-XXXX):';

  KeyEdit := TNewEdit.Create(KeyPage);
  KeyEdit.Parent := KeyPage.Surface;
  KeyEdit.Top := KeyLabel.Top + KeyLabel.Height + ScaleY(4);
  KeyEdit.Width := KeyPage.SurfaceWidth;
  KeyEdit.Text := ExpandConstant('{param:KEY|}'); { /KEY= also fills the box in a normal (not silent) run }

  KeyStatus := TNewStaticText.Create(KeyPage);
  KeyStatus.Parent := KeyPage.Surface;
  KeyStatus.Top := KeyEdit.Top + KeyEdit.Height + ScaleY(12);
  KeyStatus.Width := KeyPage.SurfaceWidth;
  KeyStatus.WordWrap := True;
  KeyStatus.Caption := '';
end;

{ Silent installs never show the page (Inno would click Next with an empty box and abort): /KEY= is used in
  CurStepChanged, and without it the plugin asks for the key inside AutoCAD. }
function ShouldSkipPage(PageID: Integer): Boolean;
begin
  Result := (KeyPage <> nil) and (PageID = KeyPage.ID) and (HasLicense() or WizardSilent());
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  { the owner gets the email as soon as the page opens (once per run; "Gửi lại yêu cầu" sends again) }
  if (KeyPage <> nil) and (CurPageID = KeyPage.ID) then
  begin
    { a key already given with /KEY=: nothing to ask the owner for }
    if (not Requested) and (Trim(KeyEdit.Text) = '') then SendRequest();
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Err: String;
begin
  Result := True;
  if (KeyPage = nil) or (CurPageID <> KeyPage.ID) then exit;
  if (Trim(KeyEdit.Text) = '') and ('{#ActivationUrl}' <> '') then
  begin
    { the sheet way: install without a key; the plugin unlocks once the owner sets the machine Active }
    Result := TaskDialogMsgBox('Chưa nhập key',
                     'Chưa nhập key. Cài tiếp và chờ chủ plugin duyệt máy này?' + #13#10 +
                     'Sau khi được duyệt: mở AutoCAD là tự dùng được (hoặc bấm "Kiểm tra lại" trong khung chat Claude).',
                     mbConfirmation, MB_YESNO, ['Cài tiếp', 'Quay lại nhập key'], 0) = IDYES;
    if Result then Log('activation: continuing without a key (the owner approves via the device sheet)');
    exit;
  end;
  SetStatus('Đang kiểm tra key...');
  Result := Activate(KeyEdit.Text, Err);
  if Result then SetStatus('Đã kích hoạt máy này.')
  else
  begin
    SetStatus(Err);
    TaskDialogMsgBox('Kích hoạt chưa được', Err, mbError, MB_OK, ['Đóng'], 0);
  end;
end;

{ ======================================================================= installing over an existing copy
  AutoCAD keeps the plugin dll open and Restart Manager cannot close AutoCAD: the user only saw the English box
  "Setup was unable to automatically close all applications". So before any file is copied: ask (in Vietnamese)
  to close AutoCAD, and stop the plugin's own helper processes (bundled node.exe, Claude Code) if any is left. }
{ Which AutoCAD blocks the upgrade (docs/ke-hoach-bo-cai-acad-dang-mo.md). ClaudeCAD is installed in this Windows
  user's own folder, so only an acad.exe of this user can hold its files: AutoCAD of another account, or of another
  product of another user, is logged and never blocks. acad-check.ps1 lists every acad.exe (pid, owner, session, path)
  and the plugin dlls held open; a dll held open blocks too, whoever holds it. }
var
  AcadMine, AcadOther, AcadLocked: TStringList;
  AcadMinePids, AcadMe: String;
  AcadProbeOk: Boolean;

function AcadField(const Line: String; Index: Integer): String;
var
  Rest: String;
  I, P: Integer;
begin
  Rest := Line;
  for I := 0 to Index - 1 do
  begin
    P := Pos('|', Rest);
    if P = 0 then begin Result := ''; exit; end;
    Rest := Copy(Rest, P + 1, Length(Rest));
  end;
  P := Pos('|', Rest);
  if P > 0 then Result := Copy(Rest, 1, P - 1) else Result := Rest;
end;

function AcadCheckRun(const Mode, Pids: String; var Lines: TArrayOfString): Boolean;
var
  Script, OutFile, Args: String;
  ResultCode: Integer;
begin
  Result := False;
  SetArrayLength(Lines, 0);
  Script := ExpandConstant('{tmp}\acad-check.ps1');
  if not FileExists(Script) then
    try
      ExtractTemporaryFile('acad-check.ps1');
    except
      Log('acad check: helper not extracted: ' + GetExceptionMessage);
      exit;
    end;
  OutFile := ExpandConstant('{tmp}\acad-check-' + Mode + '.txt');
  DeleteFile(OutFile);
  Args := '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' + Script + '" -Mode ' + Mode +
    ' -App "' + ExpandConstant('{app}') + '" -Out "' + OutFile + '"';
  if Pids <> '' then Args := Args + ' -Pids ' + Pids;
  if not Exec('powershell.exe', Args, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
  begin
    Log('acad check: powershell could not run (' + Mode + ')');
    exit;
  end;
  Result := LoadStringsFromFile(OutFile, Lines) and (GetArrayLength(Lines) > 0);
  if not Result then Log('acad check: no answer from the helper (' + Mode + ', exit ' + IntToStr(ResultCode) + ')');
end;

{ fallback without PowerShell: acad.exe of this user name only, as tasklist sees it }
function AcadRunningForThisUser(): Boolean;
var
  ResultCode: Integer;
begin
  Result := Exec(ExpandConstant('{cmd}'), '/C tasklist /FI "IMAGENAME eq acad.exe" /FI "USERNAME eq ' +
    GetEnv('USERDOMAIN') + '\' + GetUserNameString + '" /NH 2>nul | find /I "acad.exe" >nul',
    '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0);
end;

function AcadDescribe(const Line: String): String;
var
  Path: String;
begin
  Result := 'acad.exe (PID ' + AcadField(Line, 1) + ', tài khoản ' + AcadField(Line, 3) + ')';
  Path := AcadField(Line, 5);
  if Path <> '' then Result := Result + ': ' + Path;
end;

{ fills AcadMine / AcadOther / AcadLocked; logs what it saw when Verbose }
procedure ProbeAcad(Verbose: Boolean);
var
  Lines: TArrayOfString;
  I: Integer;
  Kind: String;
begin
  if AcadMine = nil then
  begin
    AcadMine := TStringList.Create;
    AcadOther := TStringList.Create;
    AcadLocked := TStringList.Create;
  end;
  AcadMine.Clear;
  AcadOther.Clear;
  AcadLocked.Clear;
  AcadMinePids := '';
  AcadProbeOk := AcadCheckRun('probe', '', Lines);
  if not AcadProbeOk then
  begin
    if AcadRunningForThisUser() then AcadMine.Add('P|?|1|' + GetEnv('USERDOMAIN') + '\' + GetUserNameString + '|?|');
    if Verbose then Log('acad check: fallback tasklist, acad.exe of this user: ' + IntToStr(AcadMine.Count));
    exit;
  end;
  for I := 0 to GetArrayLength(Lines) - 1 do
  begin
    Kind := AcadField(Lines[I], 0);
    if Kind = 'ME' then AcadMe := AcadField(Lines[I], 1)
    else if Kind = 'P' then
    begin
      if AcadField(Lines[I], 2) = '1' then
      begin
        AcadMine.Add(Lines[I]);
        if AcadMinePids <> '' then AcadMinePids := AcadMinePids + ',';
        AcadMinePids := AcadMinePids + AcadField(Lines[I], 1);
      end
      else AcadOther.Add(Lines[I]);
    end
    else if Kind = 'L' then AcadLocked.Add(AcadField(Lines[I], 1));
  end;
  if Verbose then
  begin
    Log('acad check: installing as ' + AcadMe + '; acad.exe of this user: ' + IntToStr(AcadMine.Count) +
      ', of other users: ' + IntToStr(AcadOther.Count) + ', plugin dlls held open: ' + IntToStr(AcadLocked.Count));
    for I := 0 to AcadMine.Count - 1 do Log('acad check:   this user: ' + AcadMine.Strings[I]);
    for I := 0 to AcadOther.Count - 1 do Log('acad check:   other user (does not block): ' + AcadOther.Strings[I]);
    for I := 0 to AcadLocked.Count - 1 do Log('acad check:   held open: ' + AcadLocked.Strings[I]);
  end;
end;

function AcadBlocks(): Boolean;
begin
  Result := (AcadMine.Count > 0) or (AcadLocked.Count > 0);
end;

{ seconds since midnight (Pascal Script has no tick counter); WaitForAcad handles the wrap at midnight }
function SecondsOfDay(): Integer;
var
  T: String;
begin
  T := GetDateTimeString('hh:nn:ss', '-', ':');
  Result := StrToIntDef(Copy(T, 1, 2), 0) * 3600 + StrToIntDef(Copy(T, 4, 2), 0) * 60 + StrToIntDef(Copy(T, 7, 2), 0);
end;

function SecondsSince(Started: Integer): Integer;
begin
  Result := SecondsOfDay() - Started;
  if Result < 0 then Result := Result + 86400;
end;

{ probes every 1-2 s for up to Seconds; True as soon as nothing blocks. Shows "Đang chờ AutoCAD đóng…" unless silent. }
function WaitForAcad(Seconds: Integer; const What: String): Boolean;
var
  Started, Elapsed: Integer;
  Shown: Boolean;
begin
  ProbeAcad(False);
  Result := not AcadBlocks();
  if Result then exit;
  Started := SecondsOfDay();
  Shown := (not WizardSilent) and (AcadWaitPage <> nil);
  if Shown then AcadWaitPage.Show;
  try
    repeat
      Elapsed := SecondsSince(Started);
      if Shown then
      begin
        AcadWaitPage.SetText('Đang chờ AutoCAD đóng… (' + IntToStr(Elapsed) + ' / ' + IntToStr(Seconds) + ' giây)', What);
        AcadWaitPage.SetProgress(Elapsed, Seconds);
      end;
      Sleep(1000);
      ProbeAcad(False);
      Result := not AcadBlocks();
    until Result or (SecondsSince(Started) >= Seconds);
  finally
    if Shown then AcadWaitPage.Hide;
  end;
  if Result then Log('acad check: AutoCAD closed after ' + IntToStr(SecondsSince(Started)) + ' s')
  else Log('acad check: still open after waiting ' + IntToStr(SecondsSince(Started)) + ' s');
end;

function AcadList(L: TStringList): String;
var
  I: Integer;
begin
  Result := '';
  for I := 0 to L.Count - 1 do Result := Result + '• ' + AcadDescribe(L.Strings[I]) + #13#10;
end;

function AcadOthersNote(): String;
var
  I: Integer;
  Who: String;
begin
  Result := '';
  Who := '';
  for I := 0 to AcadOther.Count - 1 do
    if Pos(AcadField(AcadOther.Strings[I], 3), Who) = 0 then
    begin
      if Who <> '' then Who := Who + ', ';
      Who := Who + AcadField(AcadOther.Strings[I], 3);
    end;
  if Who <> '' then
    Result := #13#10 + 'AutoCAD đang chạy ở tài khoản ' + Who + ': đăng nhập tài khoản đó để đóng.';
end;

{ "Đóng AutoCAD giúp tôi": ask the windows to close (AutoCAD asks to save drawings itself), wait, and only on a
  second, explicit yes stop the process. Only acad.exe of this user (acad-check.ps1 checks the owner again). }
procedure CloseAcadForUser();
var
  Lines: TArrayOfString;
  Pids: String;
begin
  if TaskDialogMsgBox('Hãy lưu bản vẽ trước',
       'Bộ cài sẽ yêu cầu AutoCAD đóng. Bản vẽ nào chưa lưu, AutoCAD sẽ hỏi lưu như khi bấm nút đóng cửa sổ.',
       mbConfirmation, MB_OKCANCEL, ['Đóng AutoCAD', 'Hủy'], 0) <> IDOK then
  begin
    Log('acad check: close for the user cancelled');
    exit;
  end;
  Pids := AcadMinePids;
  Log('acad check: asking AutoCAD to close: ' + Pids);
  AcadCheckRun('close', Pids, Lines);
  if WaitForAcad(60, 'AutoCAD có thể đang hỏi lưu bản vẽ: hãy trả lời hộp đó.') then exit;
  if AcadMine.Count = 0 then exit;
  if TaskDialogMsgBox('AutoCAD chưa đóng',
       'Có thể AutoCAD đang chờ trả lời hộp lưu bản vẽ, hoặc bị treo.' + #13#10#13#10 +
       AcadList(AcadMine) + #13#10 +
       'Buộc dừng thì phần chưa lưu của bản vẽ sẽ mất.',
       mbError, MB_YESNO, ['Buộc dừng AutoCAD', 'Không, để tôi tự xử lý'], 0) = IDYES then
  begin
    Log('acad check: user chose to stop AutoCAD: ' + AcadMinePids);
    AcadCheckRun('kill', AcadMinePids, Lines);
    WaitForAcad(15, 'Đang dừng AutoCAD…');
  end
  else Log('acad check: user declined to stop AutoCAD');
end;

procedure StopBundleProcesses();
var
  ResultCode: Integer;
  Dir, Args: String;
begin
  { only processes whose executable is inside the plugin folder: no other Node.js on the machine is touched }
  Dir := AddBackslash(ExpandConstant('{app}'));
  StringChangeEx(Dir, '''', '''''', True);
  Args := '-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command "$d = ''' + Dir + '''; ' +
    'Get-CimInstance Win32_Process | Where-Object { $_.ExecutablePath -and $_.ExecutablePath.StartsWith($d, [StringComparison]::OrdinalIgnoreCase) } | ' +
    'ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }"';
  if Exec('powershell.exe', Args, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) then
    Log('upgrade: helper processes in the plugin folder stopped (powershell exit ' + IntToStr(ResultCode) + ')')
  else
    Log('upgrade: could not run powershell to stop helper processes');
end;

function PrepareToInstall(var NeedsRestart: Boolean): String;
var
  Answer: Integer;
begin
  Result := '';
  { first install: nothing of ours is in use }
  if not DirExists(ExpandConstant('{app}\Contents')) then exit;
  ProbeAcad(True);
  if AcadBlocks() then
  begin
    Log('upgrade: AutoCAD of this user is running or a plugin dll is held open: waiting for it to close');
    { AutoCAD often runs on for 10-30 s after its window is closed }
    if not WaitForAcad(30, 'Nếu vừa đóng AutoCAD, chờ vài giây là xong.') then ProbeAcad(True);
  end;
  while AcadBlocks() do
  begin
    { silent install (many machines at once): never show a box, never close AutoCAD }
    if WizardSilent then
    begin
      Log('upgrade: silent install stopped: AutoCAD still open after waiting');
      Result := 'AutoCAD đang mở. Hãy đóng AutoCAD rồi chạy lại bộ cài ClaudeCAD.';
      exit;
    end;
    if AcadMine.Count > 0 then
      Answer := TaskDialogMsgBox('AutoCAD đang mở nên chưa cập nhật được ClaudeCAD',
        'Đang thấy:' + #13#10 + AcadList(AcadMine) + #13#10 +
        'Hãy lưu bản vẽ, đóng hết các cửa sổ AutoCAD rồi bấm Thử lại; hoặc bấm "Đóng AutoCAD giúp tôi".' + AcadOthersNote(),
        mbError, MB_YESNOCANCEL, ['Đóng AutoCAD giúp tôi', 'Thử lại', 'Hủy'], 0)
    else
    begin
      { a plugin dll is held open although no AutoCAD of this user runs }
      if TaskDialogMsgBox('Tệp của ClaudeCAD đang bị giữ',
           'Một chương trình khác đang giữ tệp của ClaudeCAD nên chưa cập nhật được.' + #13#10 + AcadOthersNote() + #13#10#13#10 +
           'Đóng AutoCAD (ở mọi tài khoản đang đăng nhập) rồi bấm Thử lại.',
           mbError, MB_RETRYCANCEL, ['Thử lại', 'Hủy'], 0) = IDRETRY then Answer := IDNO
      else Answer := IDCANCEL;
    end;
    Log('upgrade: answer ' + IntToStr(Answer) + ' (6 = close for me, 7 = retry, 2 = cancel)');
    case Answer of
      IDYES: CloseAcadForUser();
      IDNO: WaitForAcad(30, 'Đang kiểm tra lại…');
    else
      begin
        Result := 'AutoCAD đang mở. Hãy đóng AutoCAD rồi chạy lại bộ cài ClaudeCAD.';
        exit;
      end;
    end;
    ProbeAcad(True);
  end;
  StopBundleProcesses();
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  Err: String;
begin
  { silent installs: /KEY=... (without it the plugin asks for the key inside AutoCAD) }
  if (CurStep = ssInstall) and WizardSilent() and not HasLicense() then
    if ExpandConstant('{param:KEY|}') <> '' then
    begin
      if Activate(ExpandConstant('{param:KEY|}'), Err) then Log('activation: activated') else Log('activation: ' + Err);
    end
    else Log('activation: silent install without /KEY= — the plugin will ask for the key');
  { sign-in now happens inside AutoCAD ("Đăng nhập Claude" button) — nothing to type in a terminal }
  if CurStep = ssPostInstall then TrustBundle();
end;

{ Uninstall: tell the owner's device sheet ("Đã gỡ lúc"). A note only (it changes no status on the service); quick
  timeouts, and no network / no service in this build simply skips it — removing the plugin never waits on it. }
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
var
  Body: String;
begin
  if (CurUninstallStep <> usPostUninstall) or ('{#ActivationUrl}' = '') then exit;
  if HttpGetT('{#ActivationUrl}?action=uninstall&machine=' + MachineCode() + '&ver=' + UrlEncode('{#AppVersion}'), True, Body) then
    Log('activation: uninstall reported (' + Copy(Body, 1, 80) + ')')
  else
    Log('activation: uninstall not reported (no network?)');
end;
