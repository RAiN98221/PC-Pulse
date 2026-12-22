<#
.SYNOPSIS
Smoke-tests a built PCPulse.exe: it starts, shows its window and tray icon,
closing hides the window, and a second launch exits and shows the first copy.

.DESCRIPTION
Only the app's own window is captured (PrintWindow), never the desktop. The
tray menu itself still needs a try by hand. PC Pulse must not be running.

.EXAMPLE
pwsh tools/Test-Smoke.ps1 -Exe publish/win-x64/PCPulse.exe -Shot $env:TEMP/pcpulse.png
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Shot = (Join-Path ([IO.Path]::GetTempPath()) 'pcpulse-window.png')
)
$Exe = (Resolve-Path $Exe).Path
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Text; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class W {
  public delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
  public struct RECT { public int L, T, R, B; }
  public static IntPtr Find(uint target, string cls) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h, l) => { uint pid; GetWindowThreadProcessId(h, out pid); var c = new StringBuilder(256); GetClassName(h, c, 256);
      if (pid == target && c.ToString().StartsWith(cls)) { found = h; return false; } return true; }, IntPtr.Zero);
    return found;
  }
}
"@
$results = [System.Collections.Generic.List[string]]::new()
function Check($name, $ok) { $results.Add(("{0}  {1}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name)) }

Get-Process PCPulse -ErrorAction SilentlyContinue | ForEach-Object { throw "PCPulse already running (PID $($_.Id))" }
$main = Start-Process $Exe -PassThru
$id = [uint]$main.Id
$clock = [Diagnostics.Stopwatch]::StartNew()
do {
    Start-Sleep -Milliseconds 250
    $win = [W]::Find($id, 'WinUIDesktopWin32WindowClass')
    $tray = [W]::Find($id, 'H.NotifyIcon_')
} until (($win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win) -and $tray -ne [IntPtr]::Zero) -or $clock.Elapsed.TotalSeconds -gt 15 -or $main.HasExited)
"window ready after {0:N1} s" -f $clock.Elapsed.TotalSeconds | Write-Output
Start-Sleep 1
Check 'starts and stays running' (-not $main.HasExited)
Check 'main window visible' ($win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win))
Check 'tray icon window created' ($tray -ne [IntPtr]::Zero)
"memory after start: {0:N0} MB" -f ((Get-Process -Id $id).WorkingSet64 / 1MB) | Write-Output

# Screenshot of the app's own window only (PrintWindow, full content).
$r = New-Object W+RECT; [void][W]::GetWindowRect($win, [ref]$r)
$bmp = [System.Drawing.Bitmap]::new($r.R - $r.L, $r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
[void][W]::PrintWindow($win, $hdc, 2); $g.ReleaseHdc($hdc); $g.Dispose(); $bmp.Save($Shot); $bmp.Dispose()

# Closing hides the window and keeps the app in the tray.
[void][W]::PostMessage($win, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)  # WM_CLOSE
Start-Sleep 1.5
Check 'close hides the window' (-not [W]::IsWindowVisible($win))
Check 'close keeps the app running' (-not (Get-Process -Id $id -ErrorAction SilentlyContinue).HasExited)

# A second launch exits at once and brings the first copy's window back.
$second = Start-Process $Exe -PassThru
$exited = $second.WaitForExit(5000)
Start-Sleep 1.5
Check 'second launch exits' $exited
Check 'second launch shows the hidden window' ([W]::IsWindowVisible($win))
Check 'still one PCPulse process' (@(Get-Process PCPulse).Count -eq 1)

Stop-Process -Id $id
$results
