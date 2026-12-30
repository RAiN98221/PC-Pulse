<#
.SYNOPSIS
Smoke-tests a built PCPulse.exe: it starts, fills its display with no border
(or opens a window with -Windowed), shows its tray icon and no taskbar button, its
full-screen button switches between the two and back, the Progressive Day panel
shows a reading and the time, its Day / Workday switch is saved, its key opens and
its reading opens the Progressive Day page, each card opens its page
and the back button returns, the Disk page steps to the next disk, the Network
page's choice of default adapter is saved, the gear opens the settings as pages of the
dashboard (where a changed schedule, time format, theme, alarm and world clock reach the
dashboard and the settings file, and Start with Windows registers the program), closing hides
the window, and a second launch exits and shows the first copy. Then PC Pulse is started once more with
its clock set just before an alarm: the alarm rings (without its sound) over an open
page, opens its small window, shows on the Progressive Day page, and is dismissed. And once more
with two world clocks saved and told to drag the second to the first place: the new order is
saved and reaches the dashboard.

.DESCRIPTION
Only the app's own window is captured (PrintWindow), never the desktop; that
capture is black while the PC is locked. The dashboard also saves its own picture
(--snapshot) next to it, as <Shot>-dashboard.png, which works either way. Cards
and buttons are pressed through UI Automation, not the mouse, so that works on
a locked PC too. The tray menu itself still needs a try by hand. PC Pulse must not be running,
unless -Instance gives the tested copy a name of its own (then use -Windowed too, since the
running copy has the dashboard's display).
The test keeps its settings in a file of its own (--settings), not the user's, and
registers starting with Windows under a registry key of its own (--startup-key), which
it removes; what really starts with Windows is not touched.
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
    [string]$Display,
    # A name for the tested copy (--instance), so it runs beside a PC Pulse that is in use.
    [string]$Instance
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

# The copies of the tested program that are running; another PC Pulse on this PC is not counted.
function Get-Copies { @(Get-Process PCPulse -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $Exe }) }
if ($Instance) {
    Get-Copies | ForEach-Object { throw "the tested PCPulse is already running (PID $($_.Id))" }
} else {
    Get-Process PCPulse -ErrorAction SilentlyContinue | ForEach-Object { throw "PCPulse already running (PID $($_.Id))" }
}

# The program that reads the sensors with administrator rights is a file of its own beside
# PC Pulse. The test only looks for it: it never starts it and never presses its switch,
# either of which would bring up Windows' administrator prompt.
$reader = Join-Path (Split-Path (Resolve-Path $Exe) -Parent) 'PCPulseSensorReader.exe'
Check 'the sensor reader sits beside PC Pulse' (Test-Path $reader)
$named = @()
if ($Instance) { $named = '--instance', $Instance }
$appArgs = @() + $named
if ($Windowed) { $appArgs += '--windowed' }
if ($Display) { $appArgs += '--display', $Display }
$dashboardShot = [IO.Path]::ChangeExtension($Shot, $null).TrimEnd('.') + '-dashboard.png'
Remove-Item $dashboardShot -ErrorAction SilentlyContinue
$appArgs += '--snapshot', ('"{0}"' -f $dashboardShot), '--snapshot-after', '3'
$settingsFile = [IO.Path]::ChangeExtension($Shot, $null).TrimEnd('.') + '-settings.json'
Remove-Item $settingsFile -ErrorAction SilentlyContinue
$appArgs += '--settings', ('"{0}"' -f $settingsFile)
$startupKey = 'Software\PCPulse.SmokeTest'
Remove-Item "HKCU:\$startupKey" -Recurse -ErrorAction SilentlyContinue
$appArgs += '--startup-key', $startupKey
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
# They look in the dashboard, or in another of PC Pulse's windows while $scope is set to it.
$scope = $null
function Get-Scope { if ($script:scope) { $script:scope } else { [Windows.Automation.AutomationElement]::FromHandle($win) } }
function Find-Window($title) {
    $mine = [Windows.Automation.AndCondition]::new(
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ProcessIdProperty, [int]$id),
        [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::NameProperty, $title))
    [Windows.Automation.AutomationElement]::RootElement.FindFirst([Windows.Automation.TreeScope]::Children, $mine)
}
function Find-Element([Windows.Automation.ControlType]$type, $like) {
    $isType = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, $type)
    (Get-Scope).FindAll([Windows.Automation.TreeScope]::Descendants, $isType) |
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
# Outside work hours Workday shows the day, with a tag that says why.
$scale = if ($shift) { 'Workday progress' } else { 'Day progress' }
if (-not $shift) { $shift = 'Before work', 'Shift done', 'Day off' | ForEach-Object { Find-Text $_ } | Select-Object -First 1 }
Check "Workday shows the shift, or the day outside work hours ('$($shift.Current.Name)'), and is saved" ($null -ne $shift -and $null -ne (Find-Element $barType $scale) -and (Get-ClockMode) -eq 'Workday')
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
    (Get-Scope).FindAll([Windows.Automation.TreeScope]::Descendants, $isButton) |
        Where-Object { $_.Current.Name -like $like } | Select-Object -First 1
}
# A page leaves in a short move, so a button of it is given a moment to be gone.
function Test-Gone($name) { $w = [Diagnostics.Stopwatch]::StartNew(); do { if (-not (Find-Button $name)) { return $true }; Start-Sleep -Milliseconds 150 } until ($w.Elapsed.TotalSeconds -gt 3); $false }
# A button that is on its way: the window was just shown, or a page is moving in.
function Wait-Button($like, $seconds = 4) { $w = [Diagnostics.Stopwatch]::StartNew(); do { $b = Find-Button $like; if ($b) { return $b }; Start-Sleep -Milliseconds 150 } until ($w.Elapsed.TotalSeconds -gt $seconds) }
function Press($button) { $button.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke(); Start-Sleep 1 }
$details = Find-Button 'Open Progressive Day details'
if ($details) { Press $details }
$workHeading = Find-Text 'Workday · *'
Check "the reading opens the Progressive Day page ('$($workHeading.Current.Name)')" ($null -ne $details -and $null -ne $workHeading -and $null -ne (Find-Text 'Day · 2? hours') -and $null -ne (Find-Button 'Back to dashboard'))
Check 'the page shows the workday, the day and today''s figures' ($null -ne (Find-Element $barType 'Workday progress') -and $null -ne (Find-Element $barType 'Day progress') -and $null -ne (Find-Text 'Next alarm') -and $null -ne (Find-Text 'No alarms set'))
$back = Find-Button 'Back to dashboard'
if ($back) { Press $back }
Check 'back returns from the Progressive Day page' ($null -ne $back -and $null -ne (Find-Button 'Open Progressive Day details') -and (Test-Gone 'Back to dashboard'))

# A card opens its page, and the page's back button returns to the dashboard.
foreach ($card in 'CPU', 'Memory', 'GPU', 'Disk', 'Network', 'Temperatures') {
    $opener = Find-Button "$card*Open details"
    if ($opener) { Press $opener }
    $back = Find-Button 'Back to dashboard'
    Check "the $card card opens its page" ($null -ne $opener -and $null -ne $back)
    if ($back) { Press $back }
    Check "back returns from the $card page" ($null -ne $back -and $null -ne (Find-Button "$card*Open details") -and (Test-Gone 'Back to dashboard'))
}

# The Disk page steps through the disks, and comes back round to the first.
function Get-Heading {
    $isText = [Windows.Automation.PropertyCondition]::new([Windows.Automation.AutomationElement]::ControlTypeProperty, [Windows.Automation.ControlType]::Text)
    $texts = [Windows.Automation.AutomationElement]::FromHandle($win).FindAll([Windows.Automation.TreeScope]::Descendants, $isText)
    if ($texts.Count -gt 0) { $texts[0].Current.Name.Trim() }
}
# The page is waited for: on a busy PC it was once not there a second after the press.
Press (Find-Button 'Disk*Open details')
Wait-Button 'Back to dashboard' | Out-Null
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
Wait-Button 'Back to dashboard' | Out-Null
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
Check 'back on the dashboard' ($null -ne (Find-Button 'CPU*Open details') -and (Test-Gone 'Back to dashboard'))

# The gear opens the settings: five pages of the dashboard, one for each section. What is
# changed there reaches the dashboard and the settings file.
function Get-Saved { if (Test-Path $settingsFile) { Get-Content $settingsFile -Raw | ConvertFrom-Json } }
function Switch-Button($name) { $b = Find-Button $name; if ($b) { $b.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Toggle(); Start-Sleep -Milliseconds 700 } }
function Select-Radio($name) { $b = Find-Element $radioType $name; if ($b) { $b.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep 1 } }
function Select-Item($list, $item) {
    $box = Find-Element ([Windows.Automation.ControlType]::ComboBox) $list
    if (-not $box) { return }
    $open = $box.GetCurrentPattern([Windows.Automation.ExpandCollapsePattern]::Pattern)
    $open.Expand(); Start-Sleep -Milliseconds 900
    # A long list only makes the items near the chosen one, so it is asked for the one wanted.
    $found = $box.GetCurrentPattern([Windows.Automation.ItemContainerPattern]::Pattern).FindItemByProperty($null, [Windows.Automation.AutomationElement]::NameProperty, $item)
    if ($found) {
        $virtual = $null
        if ($found.TryGetCurrentPattern([Windows.Automation.VirtualizedItemPattern]::Pattern, [ref]$virtual)) { $virtual.Realize(); Start-Sleep -Milliseconds 300 }
        $found.GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select(); Start-Sleep -Milliseconds 300
    }
    try { $open.Collapse() } catch { }
    Start-Sleep -Milliseconds 700
}
function Get-Registered($key) { (Get-ItemProperty "HKCU:\$key" -ErrorAction SilentlyContinue).PCPulse }
# The settings take the dashboard's place, so what a change does there is looked at after going back.
function Open-Settings($section) { $g = Find-Button 'Open settings'; if ($g) { Press $g }; Select-Radio $section }
function Close-Settings { $b = Find-Button 'Back to dashboard'; if ($b) { Press $b } }
$gear = Find-Button 'Open settings'
if ($gear) { Press $gear }
$inSettings = $null -ne (Find-Element $radioType 'World clocks') -and $null -ne (Find-Button 'Back to dashboard')
Check 'the gear opens the settings in the dashboard''s own window' ($null -ne $gear -and $inSettings -and $null -eq (Find-Window 'PC Pulse Settings'))
if ($inSettings) {
    $today = (Get-Date).DayOfWeek
    $schedule = $null -ne (Find-Text 'Mon–Fri · 9:00 AM – 5:00 PM') -and $null -eq (Find-Button 'Add alarm')
    Select-Radio 'Alarms'; $alarms = $null -ne (Find-Button 'Add alarm') -and $null -eq (Find-Button 'Save schedule')
    Select-Radio 'World clocks'; $clocks = $null -ne (Find-Button 'Add clock')
    Select-Radio 'Appearance'; $appearance = $null -ne (Find-Element $radioType 'Dark')
    Select-Radio 'Dashboard'; $dashboard = $null -ne (Find-Element ([Windows.Automation.ControlType]::ComboBox) 'Screen')
    Check 'its pages show the schedule, the alarms, the world clocks, the appearance and the dashboard''s settings, one at a time' ($schedule -and $alarms -and $clocks -and $appearance -and $dashboard)
    Select-Radio 'Schedule'

    # Today is taken out of the workdays: the dashboard's Workday mode then shows a day off.
    $weekdays = 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'
    $wasWorkday = $weekdays -contains "$today"
    if ($wasWorkday) { Switch-Button "$today"; Press (Find-Button 'Save schedule') }
    $toast = Find-Text 'Schedule saved'
    Close-Settings
    Select-Radio 'Workday'
    Check "without $today in the schedule the dashboard shows a day off" (($null -ne $toast -or -not $wasWorkday) -and @((Get-Saved).clock.schedule.days) -notcontains [int]$today -and $null -ne (Find-Text 'Day off'))
    Open-Settings 'Schedule'
    Switch-Button "$today"
    Press (Find-Button 'Save schedule')
    Close-Settings
    Check "with $today in it the schedule is saved and the dashboard shows the shift" (@((Get-Saved).clock.schedule.days) -contains [int]$today -and $null -eq (Find-Text 'Day off'))
    Select-Radio 'Day'

    # A schedule that can't be: no workdays. It is refused and says why.
    Open-Settings 'Schedule'
    $saved = @((Get-Saved).clock.schedule.days).Count
    $on = $weekdays + 'Saturday', 'Sunday' | Where-Object { (Find-Button $_).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' }
    $on | ForEach-Object { Switch-Button $_ }
    # A switch that did not answer is pressed once more: the check is of the schedule, not of the pressing.
    $on | Where-Object { (Find-Button $_).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' } | ForEach-Object { Switch-Button $_ }
    Press (Find-Button 'Save schedule')
    $refused = $null -ne (Find-Text 'Select at least one workday.')
    $kept = @((Get-Saved).clock.schedule.days).Count
    Check "a schedule with no workdays is refused (its message shows: $refused; workdays saved: $kept, were $saved)" ($refused -and $kept -eq $saved)
    $on | ForEach-Object { Switch-Button $_ }

    # The time format and the theme are saved as they are chosen.
    Select-Radio 'Appearance'
    Select-Item 'Time format' '24-hour'
    Close-Settings
    Check 'the 24-hour clock reaches the dashboard and is saved' ((Get-Saved).clock.hour12 -eq $false -and $null -eq (Find-Text '*:?? ?M') -and $null -ne (Find-Text '??:??'))
    Open-Settings 'Appearance'
    Select-Item 'Time format' '12-hour'
    Select-Radio 'Light'
    Check 'the theme is saved' ((Get-Saved).theme -eq 'Light' -and (Get-Saved).clock.hour12 -eq $true)
    Select-Radio 'System'

    # An alarm is added and removed.
    Select-Radio 'Alarms'
    Select-Item 'Alarm hour' '15'
    Select-Item 'Alarm minute' '30'
    Press (Find-Button 'Add alarm')
    $remove = Find-Button 'Remove the 3:30 PM alarm'
    Check 'an alarm is added and saved' ($null -ne $remove -and @((Get-Saved).clock.alarmTimes) -contains '15:30')
    if ($remove) { Press $remove }
    Check 'the alarm is removed' ($null -eq (Find-Button 'Remove the 3:30 PM alarm') -and @((Get-Saved).clock.alarmTimes).Count -eq 0)

    # A world clock is added, shows the time of its zone on the dashboard, and is removed.
    Select-Radio 'World clocks'
    $tokyo = [TimeZoneInfo]::FindSystemTimeZoneById('Tokyo Standard Time')
    function Get-TokyoText([DateTimeOffset]$at) {
        $there = [TimeZoneInfo]::ConvertTime($at, $tokyo)
        $tag = switch (($there.Date - $at.LocalDateTime.Date).Days) { 1 { ', tomorrow' } -1 { ', yesterday' } default { '' } }
        'Tokyo: ' + $there.ToString('h:mm tt', [Globalization.CultureInfo]::InvariantCulture) + $tag
    }
    $nameBox = Find-Element ([Windows.Automation.ControlType]::Edit) 'Clock name'
    if ($nameBox) { $nameBox.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue('Tokyo') }
    Select-Item 'Time zone' $tokyo.DisplayName
    Press (Find-Button 'Add clock')
    $remove = Find-Button 'Remove the Tokyo clock'
    Check 'a world clock is added and saved' ($null -ne $remove -and @((Get-Saved).clock.worldClocks).Count -eq 1 -and (Get-Saved).clock.worldClocks[0].timeZoneId -eq 'Tokyo Standard Time')
    Close-Settings
    $before = [DateTimeOffset]::Now.AddSeconds(-2)
    $shown = Find-Text 'Tokyo: *'
    $expected = @((Get-TokyoText $before), (Get-TokyoText ([DateTimeOffset]::Now)))
    Check "the dashboard shows it with the time there ('$($shown.Current.Name)')" ($null -ne $shown -and $expected -contains $shown.Current.Name)
    Open-Settings 'World clocks'
    $remove = Find-Button 'Remove the Tokyo clock'
    if ($remove) { Press $remove }
    $gone = $null -ne $remove -and $null -eq (Find-Button 'Remove the Tokyo clock') -and @((Get-Saved).clock.worldClocks).Count -eq 0
    Close-Settings
    Check 'the world clock is removed' ($gone -and $null -eq (Find-Text 'Tokyo: *'))

    # Start with Windows, under the test's own registry key.
    Open-Settings 'Dashboard'
    $reallyBefore = Get-Registered 'Software\Microsoft\Windows\CurrentVersion\Run'
    Switch-Button 'Start with Windows'
    $registered = Get-Registered "$startupKey\Run"
    Check "Start with Windows registers this program ($registered)" ($registered -eq ('"{0}"' -f $Exe))
    Switch-Button 'Start with Windows'
    Check 'turning it off removes that, and what really starts with Windows is untouched' ($null -eq (Get-Registered "$startupKey\Run") -and (Get-Registered 'Software\Microsoft\Windows\CurrentVersion\Run') -eq $reallyBefore)

    # All temperature sensors is only looked at: turning it on raises Windows' administrator prompt.
    $sensors = Find-Button 'All temperature sensors'
    $sensorsOff = $sensors -and $sensors.GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq [Windows.Automation.ToggleState]::Off
    Check 'All temperature sensors is there, and off until asked for' ($sensorsOff -and -not (Get-Saved).allTemperatureSensors)

    Close-Settings
    Check 'back returns from the settings to the dashboard, and PC Pulse keeps running' ($null -ne (Find-Button 'CPU*Open details') -and (Test-Gone 'Back to dashboard') -and -not $main.HasExited -and [W]::IsWindowVisible($win))
}
# No button on the taskbar: the tray icon is the way back to the dashboard.
$onTaskbar = @()
foreach ($bar in [Windows.Automation.AutomationElement]::RootElement.FindAll([Windows.Automation.TreeScope]::Children, [Windows.Automation.Condition]::TrueCondition)) {
    if ($bar.Current.ClassName -notlike 'Shell_*TrayWnd') { continue }
    $onTaskbar += @($bar.FindAll([Windows.Automation.TreeScope]::Descendants, [Windows.Automation.Condition]::TrueCondition) |
        Where-Object { $_.Current.AutomationId -like 'Appid:*' -and $_.Current.Name -like 'PC Pulse*' })
}
Check 'has no button on the taskbar' ($onTaskbar.Count -eq 0)

# The full-screen button switches between the whole display and an ordinary window, and back.
function Get-Frame {
    $r = New-Object W+RECT; [void][W]::GetWindowRect($win, [ref]$r)
    $mi = New-Object W+MONITORINFO; $mi.Size = [Runtime.InteropServices.Marshal]::SizeOf($mi)
    [void][W]::GetMonitorInfo([W]::MonitorFromWindow($win, 2), [ref]$mi)
    [pscustomobject]@{
        Fills = $r.L -eq $mi.Monitor.L -and $r.T -eq $mi.Monitor.T -and $r.R -eq $mi.Monitor.R -and $r.B -eq $mi.Monitor.B
        Caption = ([long][W]::GetWindowLongPtr($win, -16) -band 0x00C00000) -eq 0x00C00000
        Place = "{0}x{1} at {2},{3}" -f ($r.R - $r.L), ($r.B - $r.T), $r.L, $r.T
    }
}
$before = Get-Frame
Switch-Button 'Full screen'; Start-Sleep 1
$between = Get-Frame
$did = if ($before.Fills) { 'leaves full screen for an ordinary window' } else { 'fills the display the window is on' }
Check "the full-screen button $did ($($between.Place)), and that is saved" ($between.Fills -ne $before.Fills -and $between.Caption -eq $before.Fills -and (Get-Saved).fullScreen -eq $between.Fills)
Switch-Button 'Full screen'; Start-Sleep 1
$after = Get-Frame
Check "pressing it again puts the dashboard back where it was ($($after.Place))" ($after.Fills -eq $before.Fills -and $after.Caption -eq $before.Caption -and $after.Place -eq $before.Place -and (Get-Saved).fullScreen -eq $after.Fills)

Remove-Item "HKCU:\$startupKey" -Recurse -ErrorAction SilentlyContinue
Remove-Item $settingsFile -ErrorAction SilentlyContinue

# Closing hides the window and keeps the app in the tray.
[void][W]::PostMessage($win, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero)  # WM_CLOSE
Start-Sleep 1.5
Check 'close hides the window' (-not [W]::IsWindowVisible($win))
Check 'close keeps the app running' (-not (Get-Process -Id $id -ErrorAction SilentlyContinue).HasExited)

# A second launch exits at once and brings the first copy's window back. It gets the test's own
# settings file and startup key too: should it ever fail to find the first copy and stay, it
# must not read the user's settings (which may ask for administrator rights) or their Run key.
$second = Start-Process $Exe -ArgumentList ($named + @('--mute', '--settings', ('"{0}"' -f $settingsFile), '--startup-key', $startupKey)) -PassThru
$exited = $second.WaitForExit(5000)
if (-not $exited) { Stop-Process -Id $second.Id -ErrorAction SilentlyContinue }
Start-Sleep 1.5
Remove-Item $settingsFile -ErrorAction SilentlyContinue
Remove-Item "HKCU:\$startupKey" -Recurse -ErrorAction SilentlyContinue
Check 'second launch exits' $exited
Check 'second launch shows the hidden window' ([W]::IsWindowVisible($win))
Check 'still one PCPulse process' ((Get-Copies).Count -eq 1)

Stop-Process -Id $id
(Get-Process -Id $id -ErrorAction SilentlyContinue)?.WaitForExit(5000) | Out-Null
# A stopped copy's "only one copy" lock outlives it by a moment (some 60 ms when measured). A copy
# started in that moment takes the stopped one for a running one and exits at once, so wait it out.
$lockName = 'Local\PCPulse.SingleInstance' + $(if ($Instance) { '.' + (($Instance -replace '[^A-Za-z0-9]', '') -replace '^(.{32}).*$', '$1') })
function Wait-Unlocked {
    $clock = [Diagnostics.Stopwatch]::StartNew()
    do {
        $lock = $null
        $locked = [Threading.Mutex]::TryOpenExisting($lockName, [ref]$lock)
        if ($lock) { $lock.Dispose() }
        if ($locked) { Start-Sleep -Milliseconds 50 }
    } while ($locked -and $clock.Elapsed.TotalSeconds -lt 10)
    -not $locked
}
Check 'the stopped copy lets go of its lock' (Wait-Unlocked)

# An alarm: PC Pulse is started with its clock a few seconds before one, and without its sound.
'{ "clock": { "alarmTimes": ["15:00"] } }' | Set-Content $settingsFile
$alarmArgs = $named + @('--mute', '--clock-time', ((Get-Date).ToString('yyyy-MM-dd') + 'T14:59:50'), '--settings', ('"{0}"' -f $settingsFile), '--startup-key', $startupKey)
if ($Windowed) { $alarmArgs += '--windowed' }
if ($Display) { $alarmArgs += '--display', $Display }
$main = Start-Process $Exe -ArgumentList $alarmArgs -PassThru
$id = [uint]$main.Id
$clock = [Diagnostics.Stopwatch]::StartNew()
do {
    Start-Sleep -Milliseconds 250
    $win = [W]::Find($id, 'WinUIDesktopWin32WindowClass')
} until (($win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win)) -or $clock.Elapsed.TotalSeconds -gt 15 -or $main.HasExited)
# Without a window there is nothing to look at: say so, and leave the alarm's checks out.
$again = $win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win) -and -not $main.HasExited
Check 'starts again with an alarm due' $again
if ($again) {
    $opener = Wait-Button 'CPU*Open details'
    if ($opener) { Press $opener }
    $onPage = $null -ne (Wait-Button 'Back to dashboard' 3)
    $waited = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 500; $dismiss = Find-Button 'Dismiss' } until ($dismiss -or $waited.Elapsed.TotalSeconds -gt 25 -or $main.HasExited)
    "alarm showed {0:N1} s after starting" -f $clock.Elapsed.TotalSeconds | Write-Output
    $backHome = Test-Gone 'Back to dashboard'
    Check "an alarm rings and takes the dashboard back from a page (page was open: $onPage; alarm rang: $($null -ne $dismiss); dashboard back: $backHome)" ($onPage -and $null -ne $dismiss -and $backHome)
    $scope = Find-Window 'PC Pulse alarm'
    $summary = if ($scope) { Find-Text '*% of *' }
    Check "the alarm opens its own window too ('$($summary.Current.Name)')" ($null -ne $scope -and $null -ne (Find-Text 'Alarm · 3:00 PM') -and $null -ne (Find-Button 'Dismiss') -and $null -ne $summary)
    $scope = $null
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
    Check 'and closes the alarm''s window' ($null -eq (Find-Window 'PC Pulse alarm'))
    Check 'still running after the alarm' (-not $main.HasExited)
}
if (-not $main.HasExited) { Stop-Process -Id $id; $main.WaitForExit(5000) | Out-Null }
[void](Wait-Unlocked)

# The world clocks in another order: PC Pulse is started with two clocks saved and drags the second
# to the first place itself (--drag-clock), on the settings' World clocks page. No mouse is used.
'{ "clock": { "worldClocks": [ { "name": "Tokyo", "timeZoneId": "Tokyo Standard Time" }, { "name": "London", "timeZoneId": "GMT Standard Time" } ] } }' | Set-Content $settingsFile
$dragArgs = $named + @('--mute', '--open-settings', '--settings-section', 'clocks', '--drag-clock', '2-1', '--settings', ('"{0}"' -f $settingsFile), '--startup-key', $startupKey)
if ($Windowed) { $dragArgs += '--windowed' }
if ($Display) { $dragArgs += '--display', $Display }
$main = Start-Process $Exe -ArgumentList $dragArgs -PassThru
$id = [uint]$main.Id
$clock = [Diagnostics.Stopwatch]::StartNew()
do {
    Start-Sleep -Milliseconds 250
    $win = [W]::Find($id, 'WinUIDesktopWin32WindowClass')
} until (($win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win)) -or $clock.Elapsed.TotalSeconds -gt 15 -or $main.HasExited)
$again = $win -ne [IntPtr]::Zero -and [W]::IsWindowVisible($win) -and -not $main.HasExited
Check 'starts again with two world clocks' $again
if ($again) {
    $handles = $null -ne (Wait-Button 'Move the London clock') -and $null -ne (Find-Button 'Move the Tokyo clock')
    Check 'each saved world clock has a handle to drag it by' $handles
    # The clock is picked up a second and a half after starting, held for three seconds and let go.
    $waited = [Diagnostics.Stopwatch]::StartNew()
    do { Start-Sleep -Milliseconds 500; $order = @((Get-Saved).clock.worldClocks | ForEach-Object { $_.name }) -join ', ' } until ($order -eq 'London, Tokyo' -or $waited.Elapsed.TotalSeconds -gt 15 -or $main.HasExited)
    Check "a world clock dragged to another place is saved there ('$order')" ($order -eq 'London, Tokyo')
    $first = Find-Button 'Move the *'
    Check "and the settings list the clocks in that order ('$($first.Current.Name)' first)" ($null -ne $first -and $first.Current.Name -eq 'Move the London clock')
    $back = Find-Button 'Back to dashboard'
    if ($back) { Press $back }
    [void](Test-Gone 'Back to dashboard')
    $london = Find-Text 'London: *'; $tokyo = Find-Text 'Tokyo: *'
    Check 'the dashboard shows them in that order' ($null -ne $london -and $null -ne $tokyo -and $london.Current.BoundingRectangle.Left -lt $tokyo.Current.BoundingRectangle.Left)
    Check 'still running after the drag' (-not $main.HasExited)
}
Remove-Item $settingsFile -ErrorAction SilentlyContinue
Remove-Item "HKCU:\$startupKey" -Recurse -ErrorAction SilentlyContinue
if (-not $main.HasExited) { Stop-Process -Id $id }
$results
