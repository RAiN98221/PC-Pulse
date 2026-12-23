# PC Pulse

A Windows app that combines a system monitor (CPU, memory, GPU, disk, network)
with the Progressive Day clock (how much of today or of your work shift has passed).

Built with C# / .NET 11 and WinUI 3 (Windows App SDK 2.7). It ships as a plain
`PCPulse.exe` with the .NET runtime and Windows App SDK next to it, so nothing
has to be installed first.

**Status:** step 12 of 16 (see [docs/ROADMAP.md](docs/ROADMAP.md)). The dashboard
fills its own display with no border or title bar. Across its top is the
Progressive Day panel: how far through the day or the working shift it is, on
seven-segment digits, the time, and a timeline of 48 blocks that fill up as the
time passes, with the block the present is in blinking. **Day** and **Workday**
switch between the whole day and the shift (the choice is remembered), and
**?** opens a key to the timeline's marks. A tap or click on the reading or the
timeline opens the Progressive Day page: the workday and the day one above the
other, and today's figures (time worked, the shift, the break, the next alarm, the
next shift). Daily alarms ring with one of four sounds, played once: the panel's
header gives way to an **ALARM** banner with the alarm's time, and the clock is lit
from behind in the bar's colours until **Dismiss** is pressed. An alarm found up
to five minutes late (the PC was asleep) still rings; an older one is passed
over. If a card's page is open the dashboard comes back for the alarm, and if the
dashboard is closed to the tray a Windows notification shows instead. Until the
settings window exists (step 13) the shift is Monday to Friday, 9 to 5, and there
are no alarms, unless the settings file says otherwise. Below the panel, the CPU, Memory, GPU, Disk
and Network cards are live: the reading, a chart of the last minute with a
labelled scale, and the minute's average and peak. A card blinks while its
reading is at 85% or more. The Disk card shows the disk Windows is on. The Network
card shows all adapters together, or the one adapter set as default on the
Network page.
Temperatures are read without administrator rights where Windows allows it:
NVIDIA GPUs and NVMe drives. They show on their device's card and on the
Temperatures card, in a colour that goes from cold through green to the
warning and limit colours of that device, and the Temperatures card blinks
while a device is past its warning level. The CPU, memory and SATA drives
need administrator rights (step 15) and show a dash until then. A tap or click
on a card opens its page, with the last minute on a large chart. The CPU page adds each logical processor, the system's counts and the
busiest processes; the Memory page what the memory is made up of, the commit
and pool sizes and the installed modules; the GPU page each engine and the
adapter's memory; the Disk page read and write rates, the kind of disk and how
full its volumes are, with buttons to step through the disks; the Network page
receive and send rates, link speed and addresses, with buttons to step through
the adapters and to set the one showing as the Network card's; the
Temperatures page every sensor's reading, peak and limits, with the readable
ones on one chart. The back arrow, Escape or a mouse's Back button returns to
the dashboard. A tray icon (Open, Quit) shows live CPU
and memory use in its tooltip. Only one copy runs at a time; closing the dashboard (Alt+F4)
keeps PC Pulse in the tray.

## Requirements

- Windows 10 version 2004 (build 19041) or later; x64 (ARM64 is configured but untested)
- To build: .NET SDK 11.0.101 or later (see `global.json`); the Windows App SDK
  and Windows SDK build tools come from NuGet

## Build and run

```powershell
# Debug build
dotnet build src/PCPulse.App
src/PCPulse.App/bin/Debug/net11.0-windows10.0.26100.0/win-x64/PCPulse.exe

# Release: the folder to ship, with PCPulse.exe inside
dotnet publish src/PCPulse.App -c Release -r win-x64 -o publish/win-x64

# Smoke test a build (PC Pulse must not already be running).
# Add -Windowed on a PC without the dashboard's display.
pwsh tools/Test-Smoke.ps1 -Exe publish/win-x64/PCPulse.exe

# Unit tests, plus live checks of every collector on this machine
dotnet test PCPulse.slnx
```

Unhandled exceptions are written to `%LOCALAPPDATA%\PCPulse\crash.log`; problems
the app survives, such as a performance counter that can't be read, go to
`app.log` in the same folder.

## The dashboard's display

PC Pulse is made to stay open on a small dedicated display. It finds that
display by the monitor's hardware id (the model id in its EDID, such as
`HJP7000`), which stays the same when Windows renumbers displays.

- While the display is attached, the dashboard fills it, full screen.
- While it is unplugged, the dashboard hides and PC Pulse waits in the tray.
  It returns when the display is plugged back in.
- **Open PC Pulse** in the tray menu shows the dashboard in an ordinary window
  if its display is away.

The layout is designed for 1920×1080 and scaled as a whole to the display, so
it looks the same at any resolution or Windows display scale.

Until the settings window exists (step 13), the display and the theme are
chosen on the command line:

```powershell
PCPulse.exe                      # the 7-inch HJ070NA panel (HJP7000)
PCPulse.exe --display RTK2277    # another monitor, by hardware id
PCPulse.exe --display primary    # the primary display
PCPulse.exe --windowed           # an ordinary 1280×720 window
PCPulse.exe --theme light        # light or dark; without it, follows Windows
PCPulse.exe --page cpu           # open on a page: cpu, memory, gpu, disk, network, temperatures or clock
```

The default network adapter and the Progressive Day clock's settings are
remembered in `%LOCALAPPDATA%\PCPulse\settings.json`. To try things without
changing it, name another file: `PCPulse.exe --settings C:\Temp\test-settings.json`.

Until the settings window exists, the clock's settings other than Day / Workday
can only be changed in that file, with PC Pulse closed (Quit in the tray menu):

```jsonc
{
  "clock": {
    "mode": "Workday",            // or "Day"
    "hour12": true,               // false for a 24-hour clock
    "autoDay": false,             // true: Workday shows the whole day after the shift and on days off
    "schedule": {
      "days": [1, 2, 3, 4, 5],    // 0 is Sunday
      "start": "09:00",
      "end": "17:00",             // at or before the start means the next day
      "breakStart": "12:00",      // leave both out for no break
      "breakEnd": "13:00"
    },
    "alarmTimes": ["10:30", "15:00"], // daily alarms, on a 24-hour clock
    "alarmSound": "classic"       // or "chime", "double", "ping"
  }
}
```

To save a picture of the dashboard, which also works while the PC is locked or
the display is off (a screen capture would be black):

```powershell
PCPulse.exe --snapshot C:\Temp\pulse.png                        # one picture, 5 seconds after starting
PCPulse.exe --snapshot C:\Temp\pulse.png --snapshot-after 60    # after a minute, with a full chart
PCPulse.exe --snapshot C:\Temp\pulse.png --snapshot-frames 8    # pulse-1.png ... pulse-8.png
```

To see how a hot PC looks without heating one, add degrees to every
temperature that is read:

```powershell
PCPulse.exe --add-degrees 50
```

To see the Progressive Day panel at another time of day or week, start its
clock at a local time; it runs on from there:

```powershell
PCPulse.exe --clock-time 2026-06-17T12:20:00    # a Wednesday, during the lunch break above
PCPulse.exe --clock-time 2026-06-17T14:59:50    # ten seconds before the 15:00 alarm above
PCPulse.exe --clock-time 2026-06-17T14:59:50 --mute    # the same, without the alarm's sound
```

To list the hardware ids of your monitors (the part after `DISPLAY\`):

```powershell
Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorID | Select-Object InstanceName
```

## Monitoring

`PCPulse.Monitoring` adapts the collectors of PowerToys' Command Palette
Performance Monitor (MIT, see `THIRD-PARTY-NOTICES.md`), which read the same
sources Task Manager does: `% Processor Time`, the memory list counters,
`PhysicalDisk`, `GetIfTable2` for hardware network adapters, and the
`GPU Engine` / `GPU Adapter Memory` counters with DXGI adapter names.

`SystemMonitor` samples once a second on a background thread, and only the
metrics something has subscribed to, so a hidden view costs nothing:

```csharp
using var cpu = monitor.Subscribe(Metric.Cpu);
monitor.Sampled += (_, _) => dispatcher.TryEnqueue(() => Show(monitor.Cpu!.Usage));
```

Each collector keeps a 60-second history for charts.

`Metric.Temperature` lists every sensor of the PC (`monitor.Temperature.Sensors`):
the CPU, each GPU, memory and each disk, each with its reading, whether it can
be read, and the device's usual, warning and limit temperatures. This part is
not from PowerToys. GPUs are read through the NVIDIA driver (`nvml.dll`) and
disks with Windows' storage temperature query, which answers for NVMe drives;
both work without administrator rights. A sensor that can't be read says why:
it needs administrator rights, or the device has no sensor PC Pulse can read.

The app icon (`src/PCPulse.App/Assets/PCPulse.ico` and `.png`) is generated by
`tools/Make-AppIcon.ps1` from the Progressive Day mini-bar design.

Without a code-signing certificate, Windows SmartScreen shows "Windows protected
your PC" the first time; choose **More info → Run anyway**.

## Clock logic

`src/PCPulse.Clock` is a C# port of `clock.mjs` from the Progressive Day
browser extension: how far through the day or the working shift it is, the
timeline's 48 blocks and its scale, alarms, and the wording of time left. `AlarmWatcher`
beside it decides when an alarm rings, as the extension's `alarms.mjs` does. It has
no UI and takes the time zone as a parameter. To be sure it answers as the
extension does, `tests/PCPulse.Clock.Tests/Parity` holds the extension's
JavaScript, a script that runs it for a spread of moments, schedules and time
zones (the days the clocks change among them), and the answers it gave; the
tests compare the port with those answers to the last digit. See the README in
that folder for following a change in the extension.

## Layout

```
src/PCPulse.App/           WinUI 3 app: dashboard window, tray icon, single-instance startup
src/PCPulse.App/Kiosk/     finding the dashboard's display; command-line options
src/PCPulse.App/Charts/    the line and bar charts, and their scale and curve maths
src/PCPulse.App/Dashboard/ the dashboard's cards
src/PCPulse.App/Pages/     the cards' detail pages
src/PCPulse.App/ProgressiveDay/ the Progressive Day panel: its digits, timeline, key and alarms
src/PCPulse.App/Assets/Sounds/ the alarm sounds, from the Progressive Day extension
src/PCPulse.App/Settings/  what is remembered between runs
src/PCPulse.App/Diagnostics/ saving a picture of the dashboard, simulated readings
src/PCPulse.App/Themes/    dark and light colours, shared styles
src/PCPulse.Monitoring/    collectors: CPU, memory, disk, network, GPU, battery, temperatures (no UI)
src/PCPulse.Clock/         the Progressive Day clock's logic (no UI)
tests/                     unit tests
docs/ROADMAP.md            the build plan, one feature per step
tools/                     icon generator, smoke test
```

## Plan

PC Pulse is built one feature per step; see [docs/ROADMAP.md](docs/ROADMAP.md)
for all 16 steps and what to check after each.
