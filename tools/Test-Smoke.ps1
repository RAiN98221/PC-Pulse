<#
.SYNOPSIS
Smoke-tests a built PCPulse.exe: it starts, fills its display with no border
(or opens a window with -Windowed), shows its tray icon, the Progressive Day panel
shows a reading and the time, its Day / Workday switch is saved, its key opens and
its reading opens the Progressive Day page, each card opens its page
and the back button returns, the Disk page steps to the next disk, the Network
page's choice of default adapter is saved, closing hides the window, and a second
launch exits and shows the first copy. Then PC Pulse is started once more with its
clock set just before an alarm: the alarm rings (without its sound) over an open
page, shows on the Progressive Day page, and is dismissed.

.DESCRIPTION
Only the app's own window is captured (PrintWindow), never the desktop; that
capture is black while the PC is locked. The dashboard also saves its own picture
(--snapshot) next to it, as <Shot>-dashboard.png, which works either way. Cards
and buttons are pressed through UI Automation, not the mouse, so that works on
a locked PC too. The tray menu itself still needs a try by hand. PC Pulse must not be running.
The test keeps its settings in a file of its own (--settings), not the user's.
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
$settingsFile = [IO.Path]::ChangeExtension($Shot, $null).TrimEnd('.') + '-settings.json'
Remove-Item $settingsFile -ErrorAction SilentlyContinue
$appArgs += '--settings', ('"{0}"' -f $settingsFile)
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

# The Progressive Day panel: a reading and the time, Day / Workday, and the key.
function Find-Element([Windows.Automation.ControlType]$type, $like) {
    $isType = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, $type)
    [Windows.Automation.AutomationElement]::FromHandle($win).FindAll([Windows.Automation.TreeScope]::Descendants, $isType) |
        Where-Object { $_.Current.Name -like $like } | Select-Object -First 1
}
function Find-Text($like) { Find-Element ([Windows.Automation.ControlType]::Text) $like }
function Get-ClockMode { if (Test-Path $settingsFile) { (Get-Content $settingsFile -Raw | ConvertFrom-Json).clock.mode } }
$radioType = [Windows.Automation.ControlType]::RadioButton
$barType = [Windows.Automation.ControlType]::ProgressBar
$reading = Find-Text '*% of today'
$time = Find-Text '*:?? ?M'
$bar = Find-Element $barType 'Day progress'
$percent = if ($bar) { $bar.GetCurrentPattern([Windows.Automation.RangeValuePattern]::Pattern).Current.Value } else { -1 }
Check "Progressive Day shows the day ('$($reading.Current.Name)') and the time ('$($time.Current.Name)')" ($null -ne $reading -and $null -ne $time)
Check 'its bar reads the same percent' ($null -ne $reading -and $percent -ge 0 -and $percent -le 100 -and $reading.Current.Name -eq "$percent% of today")
$workday = Find-Element $radioType 'Workday'
if ($workday) { $workday.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1 }
$shift = Find-Text '*% of shift'
if (-not $shift) { $shift = 'Before work', 'Shift complete', 'Day off' | ForEach-Object { Find-Text $_ } | Select-Object -First 1 }
Check "Workday shows the shift ('$($shift.Current.Name)') and is saved" ($null -ne $shift -and $null -ne (Find-Element $barType 'Workday progress') -and (Get-ClockMode) -eq 'Workday')
$key = Find-Element ([Windows.Automation.ControlType]::Button) 'Show the key'
if ($key) { $key.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500 }
Check 'the key opens' ($null -ne $key -and $null -ne (Find-Text 'Key') -and $null -ne (Find-Text 'Time worked'))
if ($key) { $key.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 500 }
Check 'the key closes' ($null -eq (Find-Text 'Time worked'))
$day = Find-Element $radioType 'Day'
if ($day) { $day.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1 }
Check 'Day shows the day again and is saved' ($null -ne (Find-Text '*% of today') -and (Get-ClockMode) -eq 'Day')

# The reading opens the Progressive Day page, and its back button returns.
function Find-Button($like) {
    $isButton = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Button)
    [Windows.Automation.AutomationElement]::FromHandle($win).FindAll([Windows.Automation.TreeScope]::Descendants, $isButton) |
        Where-Object { $_.Current.Name -like $like } | Select-Object -First 1
}
function Press($button) { $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1 }
$details = Find-Button 'Open Progressive Day details'
if ($details) { Press $details }
$workHeading = Find-Text 'Workday · *'
Check "the reading opens the Progressive Day page ('$($workHeading.Current.Name)')" ($null -ne $details -and $null -ne $workHeading -and $null -ne (Find-Text 'Day · 2? hours') -and $null -ne (Find-Button 'Back to dashboard'))
Check 'the page shows the workday, the day and today''s figures' ($null -ne (Find-Element $barType 'Workday progress') -and $null -ne (Find-Element $barType 'Day progress') -and $null -ne (Find-Text 'Next alarm') -and $null -ne (Find-Text 'No alarms set'))
$back = Find-Button 'Back to dashboard'
if ($back) { Press $back }
Check 'back returns from the Progressive Day page' ($null -ne $back -and $null -ne (Find-Button 'Open Progressive Day details') -and $null -eq (Find-Button 'Back to dashboard'))

# A card opens its page, and the page's back button returns to the dashboard.
foreach ($card in 'CPU', 'Memory', 'GPU', 'Disk', 'Network', 'Temperatures') {
    $opener = Find-Button "$card*Open details"
    if ($opener) { Press $opener }
    $back = Find-Button 'Back to dashboard'
    Check "the $card card opens its page" ($null -ne $opener -and $null -ne $back)
    if ($back) { Press $back }
    Check "back returns from the $card page" ($null -ne $back -and $null -ne (Find-Button "$card*Open details") -and $null -eq (Find-Button 'Back to dashboard'))
}

# The Disk page steps through the disks, and comes back round to the first.
function Get-Heading {
    $isText = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Text)
    $texts = [Windows.Automation.AutomationElement]::FromHandle($win).FindAll([Windows.Automation.TreeScope]::Descendants, $isText)
    if ($texts.Count -gt 0) { $texts[0].Current.Name.Trim() }
}
Press (Find-Button 'Disk*Open details')
$firstDisk = Get-Heading
$next = Find-Button 'Next disk'
if ($next) {
    Press $next
    $secondDisk = Get-Heading
    Check "the Disk page steps from '$firstDisk' to '$secondDisk'" ($firstDisk -like 'Disk *' -and $secondDisk -like 'Disk *' -and $secondDisk -ne $firstDisk)
    Press (Find-Button 'Previous disk')
    Check 'the Disk page steps back' ((Get-Heading) -eq $firstDisk)
} else {
    "one disk only ('$firstDisk'): stepping not tested" | Write-Output
}
Press (Find-Button 'Back to dashboard')

# The Network page's "Set as default" is saved, and gives the Network card that adapter.
Press (Find-Button 'Network*Open details')
$allAdapters = Get-Heading
$next = Find-Button 'Next network'
if ($next) {
    Check 'all adapters together are the default at first' ($null -ne (Find-Button 'Default') -and -not (Find-Button 'Default').Current.IsEnabled)
    Press $next
    $adapter = Get-Heading
    $setDefault = Find-Button 'Set as default'
    if ($setDefault) { Press $setDefault }
    $saved = if (Test-Path $settingsFile) { (Get-Content $settingsFile -Raw | ConvertFrom-Json).networkAdapterId } else { $null }
    Check "'$adapter' is set as the default network and saved" ($adapter -ne $allAdapters -and $saved -and $saved -ne 'all-physical-network-adapters' -and $null -ne (Find-Button 'Default'))
    Press (Find-Button 'Back to dashboard')
    $networkCard = Find-Button '* receiving *Open details'
    if ($networkCard) { Press $networkCard }
    Check 'the Network card opens the default adapter' ($null -ne $networkCard -and (Get-Heading) -eq $adapter)
    Press (Find-Button 'Previous network')
    Press (Find-Button 'Set as default')
    $saved = (Get-Content $settingsFile -Raw | ConvertFrom-Json).networkAdapterId
    Check 'all adapters together can be made the default again' ((Get-Heading) -eq $allAdapters -and $saved -eq 'all-physical-network-adapters')
} else {
    "no network adapter to step to: default adapter not tested" | Write-Output
}
Press (Find-Button 'Back to dashboard')
Check 'back on the dashboard' ($null -ne (Find-Button 'CPU*Open details') -and $null -eq (Find-Button 'Back to dashboard'))
Remove-Item $settingsFile -ErrorAction SilentlyContinue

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
(Get-Process -Id $id -ErrorAction SilentlyContinue)?.WaitForExit(5000) | Out-Null

# An alarm: PC Pulse is started with its clock a few seconds before one, and without its sound.
'{ "clock": { "alarmTimes": ["15:00"] } }' | Set-Content $settingsFile
$alarmArgs = @('--mute', '--clock-time', ((Get-Date).ToString('yyyy-MM-dd') + 'T14:59:50'), '--settings', ('"{0}"' -f $settingsFile))
if ($Windowed) { $alarmArgs += '--windowed' }
if ($Display) { $alarmArgs += '--display', $Display }
$main = Start-Process $Exe -ArgumentList $alarmArgs -PassThru
$id = [uint]$main.Id
$clock = [Diagnostics.Stopwatch]::StartNew()
do {
    Start-Sleep -Milliseconds 250
    $win = [W]::Find($id, 'WinUIDesktopWin32WindowClass')
} until (($win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win)) -or $clock.Elapsed.TotalSeconds -gt 15 -or $main.HasExited)
Start-Sleep -Milliseconds 500
$opener = Find-Button 'CPU*Open details'
if ($opener) { Press $opener }
$onPage = $null -ne (Find-Button 'Back to dashboard')
$waited = [Diagnostics.Stopwatch]::StartNew()
do { Start-Sleep -Milliseconds 500; $dismiss = Find-Button 'Dismiss' } until ($dismiss -or $waited.Elapsed.TotalSeconds -gt 25 -or $main.HasExited)
"alarm showed {0:N1} s after starting" -f $clock.Elapsed.TotalSeconds | Write-Output
Check 'an alarm rings and takes the dashboard back from a page' ($onPage -and $null -ne $dismiss -and $null -eq (Find-Button 'Back to dashboard'))
$banner = Find-Text 'Alarm · *'
Check "its banner names the alarm ('$($banner.Current.Name)') in place of Day / Workday" ($null -ne $banner -and $banner.Current.Name -eq 'Alarm · 3:00 PM' -and $null -eq (Find-Element $radioType 'Workday'))
$details = Find-Button 'Open Progressive Day details'
if ($details) { Press $details }
Check 'the Progressive Day page shows it ringing' ($null -ne (Find-Text 'Ringing now') -and $null -eq (Find-Text 'Next alarm'))
$back = Find-Button 'Back to dashboard'
if ($back) { Press $back }
$dismiss = Find-Button 'Dismiss'
if ($dismiss) { Press $dismiss }
Check 'Dismiss puts the header back' ($null -ne $dismiss -and $null -eq (Find-Button 'Dismiss') -and $null -eq (Find-Text 'Alarm · *') -and $null -ne (Find-Element $radioType 'Workday'))
Check 'still running after the alarm' (-not $main.HasExited)
Remove-Item $settingsFile -ErrorAction SilentlyContinue
if (-not $main.HasExited) { Stop-Process -Id $id }
$results
