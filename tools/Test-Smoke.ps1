<#
.SYNOPSIS
Smoke-tests a built PCPulse.exe: it starts, fills its display with no border
(or opens a window with -Windowed), shows its tray icon, a card opens its page
and the back button returns, closing hides the window, and a second launch
exits and shows the first copy.

.DESCRIPTION
Only the app's own window is captured (PrintWindow), never the desktop; that
capture is black while the PC is locked. The dashboard also saves its own picture
(--snapshot) next to it, as <Shot>-dashboard.png, which works either way. Cards
and buttons are pressed through UI Automation, not the mouse, so that works on
a locked PC too. The tray menu itself still needs a try by hand. PC Pulse must not be running.
Without -Windowed the display PC Pulse looks for must be attached (see -Display);
otherwise the dashboard stays hidden and the test fails.

.EXAMPLE
pwsh tools/Test-Smoke.ps1 -Exe publish/win-x64/PCPulse.exe -Shot $env:TEMP/pcpulse.png
#>
param(
    [Parameter(Mandatory)][string]$Exe,
    [string]$Shot = (Join-Path ([IO.Path]::GetTempPath()) 'pcpulse-window.png'),
    # Test the ordinary window instead of the full-screen dashboard.
    [switch]$Windowed,
    # The display to fill: a monitor hardware id or "primary". Default: the app's own.
    [string]$Display
)
$Exe = (Resolve-Path $Exe).Path
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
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
  [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
  [DllImport("user32.dll")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO i);
  [DllImport("user32.dll", EntryPoint="GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int index);
  [DllImport("user32.dll")] public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
  public struct RECT { public int L, T, R, B; }
  public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
  public static IntPtr Find(uint target, string cls) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h, l) => { uint pid; GetWindowThreadProcessId(h, out pid); var c = new StringBuilder(256); GetClassName(h, c, 256);
      if (pid == target && c.ToString().StartsWith(cls)) { found = h; return false; } return true; }, IntPtr.Zero);
    return found;
  }
}
"@
# Real pixels on every display, whatever its scale (per-monitor aware v2).
[void][W]::SetThreadDpiAwarenessContext([IntPtr](-4))
$results = [System.Collections.Generic.List[string]]::new()
function Check($name, $ok) { $results.Add(("{0}  {1}" -f ($(if ($ok) { 'PASS' } else { 'FAIL' })), $name)) }

Get-Process PCPulse -ErrorAction SilentlyContinue | ForEach-Object { throw "PCPulse already running (PID $($_.Id))" }
$appArgs = @()
if ($Windowed) { $appArgs += '--windowed' }
if ($Display) { $appArgs += '--display', $Display }
$dashboardShot = [IO.Path]::ChangeExtension($Shot, $null).TrimEnd('.') + '-dashboard.png'
Remove-Item $dashboardShot -ErrorAction SilentlyContinue
$appArgs += '--snapshot', ('"{0}"' -f $dashboardShot), '--snapshot-after', '3'
$main = Start-Process $Exe -ArgumentList $appArgs -PassThru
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
$mi = New-Object W+MONITORINFO; $mi.Size = [Runtime.InteropServices.Marshal]::SizeOf($mi)
[void][W]::GetMonitorInfo([W]::MonitorFromWindow($win, 2), [ref]$mi)
$fills = $r.L -eq $mi.Monitor.L -and $r.T -eq $mi.Monitor.T -and $r.R -eq $mi.Monitor.R -and $r.B -eq $mi.Monitor.B
$caption = ([long][W]::GetWindowLongPtr($win, -16) -band 0x00C00000) -eq 0x00C00000  # WS_CAPTION
"window {0}x{1} at {2},{3}; display {4}x{5} at {6},{7}" -f ($r.R - $r.L), ($r.B - $r.T), $r.L, $r.T, ($mi.Monitor.R - $mi.Monitor.L), ($mi.Monitor.B - $mi.Monitor.T), $mi.Monitor.L, $mi.Monitor.T | Write-Output
if ($Windowed) {
    Check 'opens in an ordinary window' ($caption -and -not $fills)
} else {
    Check 'fills its display' $fills
    Check 'has no title bar' (-not $caption)
}
$bmp = [System.Drawing.Bitmap]::new($r.R - $r.L, $r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp); $hdc = $g.GetHdc()
[void][W]::PrintWindow($win, $hdc, 2); $g.ReleaseHdc($hdc); $g.Dispose(); $bmp.Save($Shot); $bmp.Dispose()

# The dashboard's own picture: saved 3 seconds after starting, with something drawn in it.
$waited = [Diagnostics.Stopwatch]::StartNew()
while (-not (Test-Path $dashboardShot) -and $waited.Elapsed.TotalSeconds -lt 15) { Start-Sleep -Milliseconds 250 }
Start-Sleep -Milliseconds 500
$drawn = $false
if (Test-Path $dashboardShot) {
    $picture = [System.Drawing.Bitmap]::new($dashboardShot)
    "dashboard picture {0}x{1}: {2}" -f $picture.Width, $picture.Height, $dashboardShot | Write-Output
    # The page background and the CPU card's reading differ in any theme.
    $colours = @($picture.GetPixel(8, 8).ToArgb())
    for ($x = 50; $x -lt 220; $x += 2) { $colours += $picture.GetPixel($x, 436).ToArgb() }
    $drawn = $picture.Width -eq 1920 -and $picture.Height -eq 1080 -and @($colours | Sort-Object -Unique).Count -ge 3
    $picture.Dispose()
}
Check 'dashboard saves a picture of itself with the CPU card drawn' $drawn

# A card opens its page, and the page's back button returns to the dashboard.
function Find-Button($like) {
    $isButton = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
    [Windows.Automation.AutomationElement]::FromHandle($win).FindAll([Windows.Automation.TreeScope]::Descendants, $isButton) |
        Where-Object { $_.Current.Name -like $like } | Select-Object -First 1
}
function Press($button) { $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1 }
foreach ($card in 'CPU', 'Memory', 'GPU') {
    $opener = Find-Button "$card *Open details"
    if ($opener) { Press $opener }
    $back = Find-Button 'Back to dashboard'
    Check "the $card card opens its page" ($null -ne $opener -and $null -ne $back)
    if ($back) { Press $back }
    Check "back returns from the $card page" ($null -ne $back -and $null -ne (Find-Button "$card *Open details") -and $null -eq (Find-Button 'Back to dashboard'))
}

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
