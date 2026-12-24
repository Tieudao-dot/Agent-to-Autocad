# Helper of the ClaudeCAD installer (installer/ClaudeCAD.iss, PrepareToInstall): which AutoCAD blocks an upgrade,
# and closing it when the user asks. Extracted to the installer's temp folder; never installed.
#
#   -Mode probe -App <install dir> -Out <file>
#       ME|<domain\user>|<session>
#       P|<pid>|<1 = this user's>|<owner or ?>|<session>|<exe path or empty>   one line per acad.exe
#       L|<file>                                                               a plugin dll held open by someone
#   -Mode close|kill -Pids <pid,pid> -Out <file>
#       close asks the window to close (AutoCAD asks to save drawings itself); kill stops the process.
#       Only acad.exe processes of the user running the installer are touched; any other pid is skipped.
#       C|<pid>|<done|skipped|gone>
#
# Output is UTF-8 with a BOM (user names and paths may hold Vietnamese letters).
param(
  [string]$Mode = 'probe',
  [string]$App = '',
  [string]$Out = '',
  [string]$Pids = ''
)
$ErrorActionPreference = 'SilentlyContinue'
$me = [Security.Principal.WindowsIdentity]::GetCurrent().Name
$session = (Get-Process -Id $PID).SessionId
$lines = New-Object 'System.Collections.Generic.List[string]'

function Owner-Of($p) {
  $o = Invoke-CimMethod -InputObject $p -MethodName GetOwner
  if ($o -and $o.ReturnValue -eq 0 -and $o.User) {
    if ($o.Domain) { return "$($o.Domain)\$($o.User)" }
    return [string]$o.User
  }
  return '?'
}

# an acad.exe of this user: same owner, or (owner unreadable) same Windows session
function Is-Mine($p, $owner) {
  if ($owner -ne '?') { return ($owner -ieq $me) }
  return ($p.SessionId -eq $session)
}

if ($Mode -eq 'probe') {
  $lines.Add("ME|$me|$session")
  foreach ($p in @(Get-CimInstance Win32_Process -Filter "Name='acad.exe'")) {
    if (-not $p) { continue }
    $owner = Owner-Of $p
    $mine = if (Is-Mine $p $owner) { 1 } else { 0 }
    $path = if ($p.ExecutablePath) { [string]$p.ExecutablePath } else { '' }
    $lines.Add(('P|{0}|{1}|{2}|{3}|{4}' -f $p.ProcessId, $mine, $owner, $p.SessionId, $path))
  }
  if ($App) {
    $contents = Join-Path $App 'Contents'
    if (Test-Path -LiteralPath $contents) {
      foreach ($f in @(Get-ChildItem -LiteralPath $contents -Recurse -File -Filter 'ClaudeCAD.Plugin.dll')) {
        if (-not $f) { continue }
        try {
          $s = [IO.File]::Open($f.FullName, [IO.FileMode]::Open, [IO.FileAccess]::ReadWrite, [IO.FileShare]::None)
          $s.Close()
        } catch {
          $lines.Add("L|$($f.FullName)")
        }
      }
    }
  }
}
elseif ($Mode -eq 'close' -or $Mode -eq 'kill') {
  foreach ($id in ($Pids -split ',')) {
    $id = $id.Trim()
    if ($id -notmatch '^\d+$') { continue }
    $p = Get-CimInstance Win32_Process -Filter "ProcessId=$id"
    if (-not $p) { $lines.Add("C|$id|gone"); continue }
    $owner = Owner-Of $p
    if ($p.Name -ne 'acad.exe' -or -not (Is-Mine $p $owner)) { $lines.Add("C|$id|skipped"); continue }
    if ($Mode -eq 'close') {
      $proc = Get-Process -Id ([int]$id)
      if ($proc) { [void]$proc.CloseMainWindow() }
    } else {
      Stop-Process -Id ([int]$id) -Force
    }
    $lines.Add("C|$id|done")
  }
}

if ($Out) { [IO.File]::WriteAllLines($Out, $lines, (New-Object System.Text.UTF8Encoding $true)) }
exit 0
