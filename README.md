# PC Pulse

A Windows app that combines a system monitor (CPU, memory, GPU, disk, network)
with the Progressive Day clock (how much of today or of your work shift has passed).

Built with C# / .NET 11 and WinUI 3 (Windows App SDK 2.7). It ships as a plain
`PCPulse.exe` with the .NET runtime and Windows App SDK next to it, so nothing
has to be installed first.

**Status:** step 15 of 16, in its second design (see [docs/ROADMAP.md](docs/ROADMAP.md)). The dashboard
fills its own display with no border or title bar. Across its top is the
Progressive Day panel: how far through the day or the working shift it is, on
seven-segment digits, the time, and a timeline of blocks that fill up as the
time passes, with the block the present is in blinking. The day has 48 blocks
and a tick every half hour. A shift is drawn finer where the bar has room: a
tick every ten minutes from 72 px an hour, and from 120 px an hour (a shift of
up to 15 hours on this display) a tick every five minutes and 96 blocks. **Day** and **Workday**
switch between the whole day and the shift (the choice is remembered), and
**?** opens a key to the timeline's marks. A tap or click on the reading or the
timeline opens the Progressive Day page: the workday and the day one above the
other, and today's figures (time worked, the shift, the break, the next alarm, the
next shift). Up to four world clocks, added in the settings, sit between the
reading and the local time: each with its name, the time in its zone, and
**Tomorrow** or **Yesterday** when its date isn't today's here. Daily alarms ring with one of four sounds, played once: the panel's
header gives way to an **ALARM** banner with the alarm's time until **Dismiss** is
pressed. (The local clock is always lit from behind by a glow in the bar's
colours that slowly breathes.) An alarm found up
to five minutes late (the PC was asleep) still rings; an older one is passed
over. If a card's page is open the dashboard comes back for the alarm. Each alarm
also shows a Windows notification and, unless that is turned off, a small window
whose background blinks in the alarm's red,
at the top right of the main display, with its own **Dismiss**. The gear in the
panel's header, or **Settings** in the tray menu, opens the settings, which are
pages of the dashboard (see [Settings](#settings)). Until work hours are set there the shift is Monday to
Friday, 9 to 5, and there are no alarms. Below the panel, the CPU, Memory, GPU, Disk
and Network cards are live: the reading on seven-segment digits like the
clock's, a step graph of the last minute in the card's colour (one step a
second, with a blinking square on the newest), and the minute's average and
peak. The Network card has two graphs of half the height, receiving above
sending, each with its own unit and scale from its own peak of the minute, so
a small upload is not flattened by a large download; the scale ends just above
the highest second of the last 20, so the trace uses most of its half and the
scale comes down soon after a burst (an older burst still in view is drawn cut
off at the top), and its numbers carry the letter of their unit (`800K`, `2.4M`). Every reading in PC Pulse is on such digits, with the segments that are
off faintly visible; names and facts that don't change are in narrow capitals. Beside the reading the card says what the device is: the processor's
model, cores and threads; the memory installed, its kind, speed and slots; the
graphics adapter and its memory; the disk's model, kind and size; the network
adapter, its kind and link speed. A card's background blinks red (its edge stays as it is) while its
reading has averaged 85% or more over the last five seconds, so a load that
stays high sets it off and a half-second spike doesn't. For the Network card
that is 85% of 100 Mbps, receiving and sending together, or of the adapter's
link speed where that is lower: an adapter gives the speed of its link to the
router, often 1 Gbps, which the line behind the router doesn't reach. The Disk card shows the disk Windows is on and the
Network card all adapters together, unless the settings choose another. On a PC
with a second disk the card is titled Disks and has two graphs of half the
height, like the Network card: its own disk above, its letter before its model
beside the reading in the graph's colour (`C: · NVME 512GB`), and the other below, named by its kind
and drive letters at the top right (`HDD (D: E:) 12%`), with the minute's
average of each under the graphs; either disk staying busy makes the card blink.
Temperatures are read without administrator rights where Windows allows it:
NVIDIA GPUs and NVMe drives. They show on the Temperatures card, each on a
bar that runs from 20 °C to its device's limit, with those two numbers at its
ends and a mark at the warning level. The bar and the reading have one of three
colours: blue while the device is normal, yellow from its warning level and red
from its limit; the card's last line names them. While a device is past its warning
level its bar and reading blink, and at its limit the row also has a red tint behind
it. The Temperatures card itself does not blink. The CPU and SATA drives
need administrator rights and show a dash until "All temperature sensors" is
turned on in the settings (see below). Memory has no row: PC Pulse can't read
memory modules, and many have no sensor. With the mouse
over a card it lightens, its edge takes the accent colour and the pointer
becomes a hand. A tap or click
on a card opens its page, with the last minute on a large step graph. The CPU page adds each logical processor, the system's counts and the
busiest processes; the Memory page what the memory is made up of, the commit
and pool sizes and each memory slot with the module in it (its size, speed,
maker and part number, as the firmware gives them); the GPU page each engine and the
adapter's memory; the Disk page read and write rates, the disk's kind, model and
size and how full its volumes are, and under those the same for the PC's other
disks (up to two) with what each is doing now, with buttons to step through the
disks; the Network page receive and send rates in two halves of one graph, each
with a unit and a scale of its own taken from the newest 20 seconds as on the
card, the link speed, how much of the connection is in use (of 100 Mbps, or of
the link where that is slower) and the addresses, with buttons to step through
the adapters and to set the one showing as the Network card's; the
Temperatures page every sensor's reading, peak and limits, and a graph of the
last minute for each one that can be read. The back arrow, Escape or a mouse's Back button returns to
the dashboard. A page grows out of the card it was opened from and shrinks back into it
(at once, with animations turned off in Windows), and whatever can be pressed lights up
under the mouse. A tray icon (Open, Enter or Exit full screen, Settings, Quit) shows live CPU
and memory use in its tooltip. PC Pulse has no button on the taskbar and is not in Alt+Tab:
the tray icon is how its windows are brought forward. Only one copy runs at a time; closing
the dashboard (Alt+F4) keeps PC Pulse in the tray.

## Requirements

- Windows 10 version 2004 (build 19041) or later; x64 (ARM64 is configured but untested)
- To build: .NET SDK 11.0.101 or later (see `global.json`); the Windows App SDK
  and Windows SDK build tools come from NuGet
- To publish: also Visual Studio's "Desktop development with C++" tools (the
  Build Tools edition is enough), which .NET needs to compile the sensor reader
  to native code. Building and testing work without them.

## Build and run

```powershell
# Debug build
dotnet build src/PCPulse.App
src/PCPulse.App/bin/Debug/net11.0-windows10.0.26100.0/win-x64/PCPulse.exe

# Release: the folder to ship, with PCPulse.exe and PCPulseSensorReader.exe inside
dotnet publish src/PCPulse.App -c Release -r win-x64 -o publish/win-x64

# Copy that folder to C:\Program Files\PC Pulse (one administrator prompt, for the copy).
# Needed for "All temperature sensors" only; see Install and remove.
pwsh tools/Install-PCPulse.ps1

# Smoke test a build (PC Pulse must not already be running).
# Add -Windowed on a PC without the dashboard's display.
pwsh tools/Test-Smoke.ps1 -Exe publish/win-x64/PCPulse.exe

# Unit tests, plus live checks of every collector on this machine
dotnet test PCPulse.slnx

# The zip to hand out: tests, a clean Release build, artifacts/PCPulse-<version>-win-x64.zip
pwsh tools/New-Release.ps1
```

## Install and remove

Unzip `PCPulse-<version>-win-x64.zip` anywhere you like (it holds one folder,
`PCPulse`) and run `PCPulse.exe`; the .NET runtime and the Windows App SDK are
in the folder. To have it start with Windows, turn on **Start with Windows** in
its settings. If you later move the folder, turn that switch off and on again
(`Install-PCPulse.ps1` does this for the copy it installs, see below).

**All temperature sensors** is the one thing that doesn't work from just any
folder: before PC Pulse asks Windows for administrator rights it checks that
only administrators could have changed its files (see Settings). For that,
run `Install-PCPulse.ps1` from the unzipped folder (in the repository:
`tools/Install-PCPulse.ps1`, which takes the build in `publish/win-x64`). It
copies PC Pulse to `C:\Program Files\PC Pulse`; Windows asks for administrator
rights once, for the copy. The script starts nothing with those rights and sets
up nothing: no service, no scheduled task. If **Start with Windows** is on for
another copy of PC Pulse, the script points that entry (a value of your own
`Run` key, changed without administrator rights) at the installed copy, so that
Windows starts the copy that can ask for the rights; it makes no entry where
there is none, and one you turned off stays off. Start
`C:\Program Files\PC Pulse\PCPulse.exe` yourself afterwards. A newer version
is installed the same way, after choosing **Quit** in the old one's tray menu.
A copy that runs from any other folder says so on the Dashboard page of its
settings.

To remove it: turn **Start with Windows** off, choose **Quit** in the tray menu,
then delete the folder (from Program Files: `Install-PCPulse.ps1 -Remove`, which
also takes away a **Start with Windows** entry that pointed at that copy) and
`%LOCALAPPDATA%\PCPulse` (the settings and logs).

`tools/New-Release.ps1` takes the version from `Directory.Build.props`, or from
`-Version 1.0.0`; `-Smoke` also runs the smoke test on the build before zipping
it. It writes the zip's SHA-256 beside it and makes no tag and no GitHub release.

Unhandled exceptions are written to `%LOCALAPPDATA%\PCPulse\crash.log`, also
those in work the window's thread takes from its queue or a timer and on the
app's other threads, which Windows would otherwise end the program for without
a word; problems the app survives, such as a performance counter that can't be
read, go to `app.log` in the same folder.

## The dashboard's display

PC Pulse is made to stay open on a small dedicated display. It finds that
display by the monitor's hardware id (the model id in its EDID, such as
`HJP7000`), which stays the same when Windows renumbers displays.

- While the display is attached, the dashboard fills it, full screen.
- While it is unplugged, the dashboard hides and PC Pulse waits in the tray.
  It returns when the display is plugged back in.
- **Open PC Pulse** in the tray menu shows the dashboard in an ordinary window
  if its display is away.

### Full screen, or a window on any screen

The button with four corners in the Progressive Day panel's header (left of the
gear), **Exit full screen** / **Enter full screen** in the tray menu, and F11 all
switch between the two:

- **Exit full screen** turns the dashboard into an ordinary window on the same
  display. It can be moved to any screen and resized; where it is left is
  remembered. Its close button hides it to the tray.
- **Enter full screen** fills the display the window is on at that moment, and
  that display becomes the dashboard's (the same setting as **Screen** on the
  settings' Dashboard page). Of two monitors of one model, the one it was made full
  screen on is the one filled again at the next start.

The choice is kept, so PC Pulse starts the way it was left.

The layout is designed for 1920×1080 and scaled as a whole to the display, so
it looks the same at any resolution or Windows display scale.

The display and the theme are chosen in the settings. For one run, the
command line wins over them:

```powershell
PCPulse.exe                      # the display in the settings; at first the 7-inch HJ070NA panel (HJP7000)
PCPulse.exe --display RTK2277    # another monitor, by hardware id
PCPulse.exe --display primary    # the primary display
PCPulse.exe --windowed           # an ordinary window for this run (1280×720 unless it was left elsewhere)
PCPulse.exe --theme light        # light or dark, whatever the settings say
PCPulse.exe --page cpu           # open on a page: cpu, memory, gpu, disk, network, temperatures or clock
PCPulse.exe --open-settings      # open the settings at the start
PCPulse.exe --open-settings --settings-section alarms   # on one of their pages: schedule, alarms, clocks, appearance or dashboard
```

## Settings

The gear in the Progressive Day panel's header, or **Settings** in the tray
menu, opens the settings in the dashboard's own window, in place of the
dashboard: five pages with a list of them at the left, and the back arrow,
Escape or a mouse's Back button returns to the dashboard. They follow the
settings page of the Progressive Day extension:

- **Schedule**: the workdays, the shift's start and end, an optional break, and
  whether Workday mode shows the whole day outside work hours (before and after
  the shift and on days off; the timeline moves over to the shift by itself when
  it begins, and back to the day when it ends; on until it is switched off). A
  preview draws the day as the dashboard's timeline will. **Save schedule**
  saves it; hours that can't be (no workdays, a break outside the shift) are
  refused with the reason.
- **Daily alarms**: add and remove alarms, choose one of four sounds and try it,
  and turn the alarm's small window on or off.
- **World clocks**: up to four clocks for other time zones, each with a short
  name (14 characters at most) and one of Windows' time zones. They follow the
  12- or 24-hour clock and each zone's daylight saving time. Under each saved
  clock is how far its zone is from this PC's right now.
- **Appearance**: the theme (Windows' own, light or dark) and the 12- or
  24-hour clock.
- **Dashboard**: which display the dashboard fills, whether PC Pulse starts
  with Windows, whether all temperature sensors are read, and which disk and
  which network adapter their cards show.

Everything but the schedule is saved as it is changed, and the dashboard
follows at once. **Start with Windows** adds PC Pulse to your own account's
startup programs (the `Run` key of the current user), which needs no
administrator rights; turning PC Pulse off under Startup apps in Windows'
settings or Task Manager is respected.

**All temperature sensors** adds the temperatures only an administrator can
read: the CPU's and SATA drives'. It is off unless you turn it on. While it is
on, PC Pulse asks Windows for administrator rights each time it starts, with
Windows' own prompt; answer No and it runs as before. The dashboard comes to the
front for the request and makes it in its own name, so that the prompt opens in
front, also when PC Pulse starts with Windows, and does not wait as a blinking
button in the taskbar. The rights go to a small
program of its own, `PCPulseSensorReader.exe` ("PC Pulse sensor reader" in the
prompt), not to the dashboard: the reader has no window, takes no input, writes
no files, sends its readings to the dashboard and ends with it. Nothing is set
up that could start it without the prompt. If the reader can't be started, or
stops while PC Pulse runs, a notification says so and the two temperatures go
back to a dash.

The reader is compiled to native code and has no .NET runtime in it, so the
settings that can make a .NET program load other code as it starts (environment
variables of your account, for one) mean nothing to it.

- **SATA drives** are read from their SMART data, once a minute, and not while
  the drive is spun down, so reading never wakes it.
- **The CPU** also needs the [PawnIO](https://pawnio.eu) driver, which PC Pulse
  neither includes nor installs. Install its official signed edition (2.2.0 or
  newer, not the "Unrestricted" one) from that site. PawnIO is a signed kernel
  driver that only administrators can open and that only runs modules signed by
  its author. PC Pulse uses the official IntelMSR module, shipped unchanged in
  its `PawnIO` folder with a notice, to read two registers: the package
  temperature and the temperature the processor throttles at. Intel processors
  only, for now. Without the driver the CPU row says so.
- **Memory** modules are not read and have no row; many have no sensor.

PC Pulse only asks for administrator rights from a folder that only
administrators can change, such as `C:\Program Files\PC Pulse` (see Install and
remove). Anywhere else, a program running as you could replace the reader or
the files beside it, and that is what you would then approve at the prompt. So
PC Pulse looks first: at its folder, at every file in it, and at the folders
above it. Each must belong to Windows or the Administrators group, and nobody
else may be allowed to change it. If one fails, PC Pulse asks for nothing, says
why in a notification, and the two temperatures stay a dash; `app.log` names
the file or folder.

Two monitors of the same model have the same hardware id, so the list of
displays shows them as one; the dashboard then goes to the main display if that
is one of them, or else the first.

The settings are kept in `%LOCALAPPDATA%\PCPulse\settings.json`. If that file
can't be read (a slip while editing it by hand, say), PC Pulse starts with its
defaults, says so in a notification and first copies the file to
`settings.json.unreadable` beside it, so nothing in it is lost. To try things
without changing it, name another file: `PCPulse.exe --settings C:\Temp\test-settings.json`.
To try the **Start with Windows** switch without changing what starts with
Windows, give it a registry key of its own under your account:
`PCPulse.exe --startup-key Software\PCPulseTest`.

The file can also be edited by hand, with PC Pulse closed (Quit in the tray menu):

```jsonc
{
  "theme": "System",              // or "Light", "Dark"
  "displayId": "HJP7000",         // a monitor's hardware id, or "primary"
  "displayAt": { "x": -1920, "y": 0 },  // that display's corner, to tell two monitors of one model apart; may be left out
  "fullScreen": true,             // false: an ordinary window
  "window": { "x": 312, "y": 184, "width": 1296, "height": 759 },  // where that window was left, in pixels; may be left out
  "diskNumber": 1,                // the Disk card's disk; leave out for the disk Windows is on
  "networkAdapterId": null,       // the Network card's adapter; null for all together
  "clock": {
    "mode": "Workday",            // or "Day"
    "hour12": true,               // false for a 24-hour clock
    "autoDay": true,              // Workday shows the whole day outside work hours (before and after the shift, days off); false keeps the shift
    "schedule": {
      "days": [1, 2, 3, 4, 5],    // 0 is Sunday
      "start": "09:00",
      "end": "17:00",             // at or before the start means the next day
      "breakStart": "12:00",      // leave both out for no break
      "breakEnd": "13:00"
    },
    "alarmTimes": ["10:30", "15:00"], // daily alarms, on a 24-hour clock
    "alarmSound": "classic",      // or "chime", "double", "ping"
    "alarmWindow": true,          // false: no small window for an alarm
    "worldClocks": [              // at most 4; a zone Windows doesn't know is not shown
      { "name": "Tokyo", "timeZoneId": "Tokyo Standard Time" }
    ]
  }
}
```

To save a picture of the dashboard, which also works while the PC is locked or
the display is off (a screen capture would be black). With `--page` or
`--open-settings` the picture is of that page; an alarm's window that is open
gets one too (`pulse-alarm.png`):

```powershell
PCPulse.exe --snapshot C:\Temp\pulse.png                        # one picture, 5 seconds after starting
PCPulse.exe --snapshot C:\Temp\pulse.png --snapshot-after 60    # after a minute, with a full chart
PCPulse.exe --snapshot C:\Temp\pulse.png --snapshot-frames 8    # pulse-1.png ... pulse-8.png
```

To see a button as it looks with the mouse on it, without the mouse, name it as
a screen reader would:

```powershell
PCPulse.exe --mouse-on "Open settings" --snapshot C:\Temp\pulse.png
PCPulse.exe --page settings --mouse-on "Save schedule" --snapshot C:\Temp\pulse.png
```

To see how a hot PC looks without heating one, add degrees to every
temperature that is read:

```powershell
PCPulse.exe --add-degrees 50
```

To see the Network card and page with a busy connection without filling yours,
add megabits per second to what is received; from 85 the card blinks:

```powershell
PCPulse.exe --add-mbps 90
```

To see the Progressive Day panel at another time of day or week, start its
clock at a local time; it runs on from there:

```powershell
PCPulse.exe --clock-time 2026-06-17T12:20:00    # a Wednesday, during the lunch break above
PCPulse.exe --clock-time 2026-06-17T14:59:50    # ten seconds before the 15:00 alarm above
PCPulse.exe --clock-time 2026-06-17T14:59:50 --mute    # the same, without the alarm's sound (or Test sound's)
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

`SystemMonitor` samples twice a second on a background thread, and only the
metrics something has subscribed to, so a hidden view costs nothing. A metric
nobody watched for a while starts its history again instead of joining old
readings to new ones, and the list of disks is looked at every ten seconds, so
a drive plugged in or taken out shows up without a restart:

```csharp
using var cpu = monitor.Subscribe(Metric.Cpu);
monitor.Sampled += (_, _) => dispatcher.TryEnqueue(() => Show(monitor.Cpu!.Usage));
```

Each collector keeps a 60-second history for charts.

What the hardware is, for the cards, is read once and without administrator
rights: the processor's core count (`CpuStats.CoreCount`), the memory's kind
such as DDR4 from the firmware's SMBIOS table (`MemoryHardware.Modules`), and
each disk's model and size (`DiskDevices.Get`). The model, size and core count
are not from PowerToys.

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
timeline's blocks and its scale, alarms, the wording of time left and the
line an alarm's notification carries (from the extension's `toolbar.mjs`). `AlarmWatcher`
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
src/PCPulse.App/Kiosk/     finding the dashboard's display and its name; placing windows; command-line options
src/PCPulse.App/Charts/    the step graphs and level bars, and their scale maths
src/PCPulse.App/Dashboard/ the dashboard's cards
src/PCPulse.App/Pages/     the cards' detail pages
src/PCPulse.App/ProgressiveDay/ the Progressive Day panel: its digits, timeline, key, world clocks and alarms; the alarm's window
src/PCPulse.App/Assets/Sounds/ the alarm sounds, from the Progressive Day extension
src/PCPulse.App/Settings/  what is remembered between runs; the settings pages; starting with Windows
src/PCPulse.App/Diagnostics/ saving pictures of the app's windows, simulated readings
src/PCPulse.App/Themes/    dark and light colours, shared styles
src/PCPulse.SensorReader/  the reader that runs with administrator rights, compiled to native code
src/PCPulse.Monitoring/    collectors: CPU, memory, disk, network, GPU, battery, temperatures (no UI)
src/PCPulse.Clock/         the Progressive Day clock's logic (no UI)
tests/                     unit tests
docs/ROADMAP.md            the build plan, one feature per step
tools/                     icon generator, smoke test, release zip, copy to Program Files
```

## Plan

PC Pulse is built one feature per step; see [docs/ROADMAP.md](docs/ROADMAP.md)
for all 16 steps and what to check after each.
