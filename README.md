# PC Pulse

A Windows app for a small dedicated display: a system monitor (CPU, memory, GPU,
disks, network, temperatures) under the Progressive Day clock, which shows how
much of today or of your work shift has passed.

- Built with C# / .NET 11 and WinUI 3 (Windows App SDK 2.7).
- Ships as a plain `PCPulse.exe` with the .NET runtime and the Windows App SDK
  next to it, so nothing has to be installed first.
- Current version: 1.3.0. The zip is on the
  [releases page](https://github.com/RAiN98221/PC-Pulse/releases).

## Contents

- [What it shows](#what-it-shows)
- [Install and remove](#install-and-remove)
- [The dashboard's display](#the-dashboards-display)
- [Settings](#settings)
- [All temperature sensors](#all-temperature-sensors)
- [The settings file](#the-settings-file)
- [Command line](#command-line)
- [Logs](#logs)
- [Building from source](#building-from-source)
- [How it works](#how-it-works)
- [Project layout](#project-layout)

## What it shows

The dashboard fills its own display with no border or title bar: the
Progressive Day panel across the top, and six cards below it.

Every reading in PC Pulse is on seven-segment digits, with the segments that
are off faintly visible; names and facts that don't change are in narrow
capitals. Whatever can be pressed lights up under the mouse.

### The Progressive Day panel

- **The reading**: how far through the day or the working shift it is, and the
  local time, lit from behind by a glow in the bar's colours that slowly
  breathes.
- **The timeline**: blocks that fill up as the time passes, with the block the
  present is in blinking. The day has 48 blocks and a tick every half hour. A
  shift is drawn finer where the bar has room: a tick every ten minutes from
  72 px an hour, and from 120 px an hour (a shift of up to 15 hours on this
  display) a tick every five minutes and 96 blocks.
- **Day** and **Workday** switch between the whole day and the shift; the
  choice is remembered. In Workday mode the whole day shows outside work hours
  (before and after the shift and on days off), and the timeline moves over to
  the shift by itself when it begins; this can be switched off in the settings.
  Until work hours are set, the shift is Monday to Friday, 9 to 5.
- **?** opens a key to the timeline's marks.
- **World clocks**: up to four, added in the settings, sit between the reading
  and the local time. Each has its name, the time in its zone, and **Tomorrow**
  or **Yesterday** when its date isn't today's here. Drag a clock sideways to
  put it in another place among them; the order is saved when you let go.
- **The Progressive Day page**: a tap or click on the reading or the timeline
  opens it. It shows the workday and the day one above the other, and today's
  figures: time worked, the shift, the break, the next alarm, the next shift.
- **The header's buttons**: the four corners switch full screen on and off, and
  the gear opens the [settings](#settings).

**Alarms** are daily and ring with one of four sounds, played once. There are
none until you add one.

- The panel's header gives way to an **ALARM** banner with the alarm's time
  until **Dismiss** is pressed. If a card's page is open, the dashboard comes
  back for the alarm.
- Each alarm also shows a Windows notification and, unless that is turned off,
  a small window at the top right of the main display whose background blinks
  in the alarm's red, with its own **Dismiss**.
- An alarm found up to five minutes late (the PC was asleep) still rings; an
  older one is passed over.

### The cards

The CPU, Memory, GPU, Disk and Network cards each show:

- the reading;
- a step graph of the last minute in the card's colour, one step a second, with
  a blinking square on the newest;
- the minute's average and peak;
- what the device is, beside the reading.

| Card | Beside the reading |
| --- | --- |
| CPU | the processor's model, cores and threads |
| Memory | the memory installed, its kind, speed and slots |
| GPU | the graphics adapter and its memory |
| Disk | the disk's model, kind and size (with two disks, see below) |
| Network | nothing: its two readings share the row, and the adapter and its link speed are at the top right |

**The Network card** shows all adapters together, unless the settings choose
one. Receiving and sending are readings of the same weight, side by side on one
level, each behind the arrow of its direction and in its graph's colour. The
adapter's name and its link speed (`Realtek PCIe GbE · 1 Gbps`) are at the top
right; the kind of connection is on the Network page. It has two graphs of half
the height, receiving above sending, each with
its own unit and scale, so a small upload is not flattened by a large download.
The scale ends just above the highest second of the last 20, so the trace uses
most of its half and the scale comes down soon after a burst (an older burst
still in view is drawn cut off at the top). Its numbers carry the letter of
their unit (`800K`, `2.4M`).

**The Disk card** shows the disk Windows is on, unless the settings choose
another. On a PC with a second disk the card is titled Disks and gives both
disks the same weight:

- the two readings stand side by side on one level, each in its graph's colour,
  with the disk's drive letters and under them its kind and size beside it
  (`C:` over `SSD 477 GB`, `D: E:` over `HDD 1.82 TB`);
- there are two graphs of half the height, like the Network card: the card's
  own disk above, the other below;
- the minute's average of each is under the graphs.

With more than two disks the card has the first other one; the rest are on the
Disk page, where a disk's model is as well.

**A busy device**: a card's background blinks red (its edge stays as it is)
while its reading has averaged 85% or more over the last five seconds, so a
load that stays high sets it off and a half-second spike doesn't.

- On the Disks card, either disk staying busy makes the card blink.
- For the Network card that is 85% of 100 Mbps, receiving and sending together,
  or of the adapter's link speed where that is lower. An adapter gives the
  speed of its link to the router, often 1 Gbps, which the line behind the
  router doesn't reach.

**With the mouse** over a card it lightens, its edge takes the accent colour
and the pointer becomes a hand. A tap or click opens the card's
[page](#the-cards-pages).

### The Temperatures card

Each device has a bar that runs from 20 °C to its limit, with those two numbers
at its ends and a mark at the warning level. Where a bar starts and where a
device turns to warning and to critical can be changed for each kind of device
in the [settings](#settings), on their Temperatures page.

- The bar and the reading are blue while the device is normal, yellow from its
  warning level and red from its limit; the card's last line names the colours.
- While a device is past its warning level its bar and reading blink, and at
  its limit the row also has a red tint behind it. The card itself does not
  blink.

| Device | Read |
| --- | --- |
| NVIDIA GPUs, NVMe drives | without administrator rights |
| The CPU, SATA drives | only with [All temperature sensors](#all-temperature-sensors) turned on; a dash until then |
| Memory | not at all, so it has no row: PC Pulse can't read memory modules, and many have no sensor |

**Fan speeds.** The CPU's and the GPU's rows say, after the name, how fast the
fan that cools the device turns, in revolutions per minute, in the colour of
the device's temperature: a fan that turns fast beside a red temperature is
red as well. A row whose fan can't be read has none; disks have no fan of
their own.

| Fan | Read |
| --- | --- |
| An NVIDIA GPU's | without administrator rights, from the NVIDIA driver, with its share of full speed. Of a card's fans the fastest is shown; a card that stops its fans while it is cool reads 0 |
| The CPU's | only on Lenovo desktop PCs that have Lenovo's own fan interface, and only with [All temperature sensors](#all-temperature-sensors) turned on. On other PCs no CPU fan is shown |

### The cards' pages

Each page has the last minute on a large step graph. The back arrow, Escape or
a mouse's Back button returns to the dashboard. A page grows out of the card it
was opened from and shrinks back into it (at once, with animations turned off
in Windows).

| Page | What it adds |
| --- | --- |
| CPU | each logical processor, the system's counts and the busiest processes; the CPU fan's speed beside its temperature |
| Memory | what the memory is made up of, the commit and pool sizes, and each memory slot with the module in it (its size, speed, maker and part number, as the firmware gives them) |
| GPU | each engine and the adapter's memory; the fan's speed and its share of full speed beside the temperature |
| Disk | read and write rates, the disk's kind, model and size and how full its volumes are; under those the same for the PC's other disks (up to two) with what each is doing now; buttons to step through the disks |
| Network | receive and send rates in two halves of one graph, each with a unit and a scale of its own taken from the newest 20 seconds as on the card; the link speed; how much of the connection is in use (of 100 Mbps, or of the link where that is slower); the addresses; buttons to step through the adapters and to set the one showing as the Network card's |
| Temperatures | every sensor's reading, peak and limits, and a graph of the last minute for each one that can be read, from the device's start to its critical level; a device whose range was changed in the settings is marked "Custom range"; the fans' speeds at the right of the readings |

### The tray icon

PC Pulse has no button on the taskbar and is not in Alt+Tab: the tray icon is
how its windows are brought forward.

- Its menu: **Open PC Pulse**, **Enter** or **Exit full screen**, **Settings**,
  **Quit**.
- Its tooltip shows live CPU and memory use.
- Only one copy runs at a time. Closing the dashboard (Alt+F4) keeps PC Pulse
  in the tray.

## Install and remove

**Requirements:** Windows 10 version 2004 (build 19041) or later, x64. (ARM64
is configured but untested.)

### Run it

1. Unzip `PCPulse-<version>-win-x64.zip` anywhere you like. It holds one
   folder, `PCPulse`.
2. Run `PCPulse.exe`. The .NET runtime and the Windows App SDK are in the
   folder.

Without a code-signing certificate, Windows SmartScreen shows "Windows
protected your PC" the first time; choose **More info → Run anyway**.

To have it start with Windows, turn on **Start with Windows** in its settings.
If you later move the folder, turn that switch off and on again.

### Install to Program Files

This is needed for [All temperature sensors](#all-temperature-sensors) only:
before PC Pulse asks Windows for administrator rights, it checks that only
administrators could have changed its files.

1. Run `Install-PCPulse.ps1` from the unzipped folder. (In the repository it is
   `tools/Install-PCPulse.ps1`, which takes the build in `publish/win-x64`.)
2. Answer Windows' prompt. It asks for administrator rights once, for the copy
   to `C:\Program Files\PC Pulse`.
3. Start `C:\Program Files\PC Pulse\PCPulse.exe` yourself.

What the script does and doesn't do:

- It starts nothing with administrator rights and sets up nothing: no service,
  no scheduled task.
- If **Start with Windows** is on for another copy of PC Pulse, it points that
  entry at the installed copy, so that Windows starts the copy that can ask for
  the rights. The entry is a value of your own `Run` key, changed without
  administrator rights. The script makes no entry where there is none, and one
  you turned off stays off.

A newer version is installed the same way, after choosing **Quit** in the old
one's tray menu. A copy that runs from any other folder says so on the
Dashboard page of its settings.

### Remove it

1. Turn **Start with Windows** off.
2. Choose **Quit** in the tray menu.
3. Delete the folder. From Program Files: `Install-PCPulse.ps1 -Remove`, which
   also takes away a **Start with Windows** entry that pointed at that copy.
4. Delete `%LOCALAPPDATA%\PCPulse` (the settings and logs).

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

Two monitors of the same model have the same hardware id, so the list of
displays in the settings shows them as one; the dashboard then goes to the main
display if that is one of them, or else the first.

To list the hardware ids of your monitors (the part after `DISPLAY\`):

```powershell
Get-CimInstance -Namespace root\wmi -ClassName WmiMonitorID | Select-Object InstanceName
```

### Full screen, or a window on any screen

The button with four corners in the Progressive Day panel's header (left of the
gear), **Exit full screen** / **Enter full screen** in the tray menu, and F11 all
switch between the two:

- **Exit full screen** turns the dashboard into an ordinary window on the same
  display. It can be moved to any screen and resized; where it is left is
  remembered. Its close button hides it to the tray.
- **Enter full screen** fills the display the window is on at that moment, and
  that display becomes the dashboard's (the same setting as **Screen** on the
  settings' Dashboard page). Of two monitors of one model, the one it was made
  full screen on is the one filled again at the next start.

The choice is kept, so PC Pulse starts the way it was left.

## Settings

The gear in the Progressive Day panel's header, or **Settings** in the tray
menu, opens the settings in the dashboard's own window, in place of the
dashboard: six pages with a list of them at the left. The back arrow, Escape
or a mouse's Back button returns to the dashboard. They follow the settings
page of the Progressive Day extension.

| Page | What is set there |
| --- | --- |
| Schedule | the workdays, the shift's start and end, an optional break, and whether Workday mode shows the whole day outside work hours (on until it is switched off) |
| Daily alarms | add and remove alarms, choose one of four sounds and try it, and turn the alarm's small window on or off |
| World clocks | up to four clocks for other time zones, each with a short name (14 characters at most) and one of Windows' time zones, in the order you drag them into |
| Appearance | the theme (Windows' own, light or dark) and the 12- or 24-hour clock |
| Dashboard | which display the dashboard fills, whether PC Pulse starts with Windows, whether all temperature sensors are read, and which disk and which network adapter their cards show |
| Temperatures | for the CPU, the GPU, SSDs and hard drives: where the temperature bar and graph start, and from which temperature the device is shown as warning and as critical |

Everything but the schedule is saved as it is changed, and the dashboard
follows at once.

- **The schedule** has a preview that draws the day as the dashboard's timeline
  will. **Save schedule** saves it; hours that can't be (no workdays, a break
  outside the shift) are refused with the reason.
- **World clocks** follow the 12- or 24-hour clock and each zone's daylight
  saving time. Under each saved clock is how far its zone is from this PC's
  right now. The dashboard shows them in the order of the list: drag a clock by
  the six dots at its left to move it, or put the keyboard on the dots and
  press Alt+Up or Alt+Down. Dragging a clock on the dashboard or on the
  Progressive Day page changes the same order.
- **Temperatures** has a row for each kind of device this PC has a sensor
  for, with the reading now and three lists. Until something is chosen a bar
  starts at 20 °C and the levels are the device's own (**Auto**): the limit it
  reports, or the usual one for its kind where it reports none. A start goes
  from 0 to 40 °C in steps of five. A level can be set lower than the device's
  own limit, not higher, because at that limit the device slows down or
  switches off whatever PC Pulse shows; hard drives report no limit, so theirs
  can go up to 70 °C. A warning level left on Auto stays as far below the
  critical level as it was, and is always at least 5 °C above the start. What
  was chosen by hand has the accent colour, **Reset all** goes back to every
  device's own values, and with several drives of a kind the row shows the
  hottest one.
- **Start with Windows** adds PC Pulse to your own account's startup programs
  (the `Run` key of the current user), which needs no administrator rights.
  Turning PC Pulse off under Startup apps in Windows' settings or Task Manager
  is respected.

## All temperature sensors

This switch, on the settings' Dashboard page, adds the temperatures only an
administrator can read: the CPU's and SATA drives'. It is off unless you turn
it on, and it works only from a folder that only administrators can change:
see [Install to Program Files](#install-to-program-files).

### What happens while it is on

- PC Pulse asks Windows for administrator rights each time it starts, with
  Windows' own prompt. Answer No and it runs as before.
- The dashboard comes to the front for the request and makes it in its own
  name, so that the prompt opens in front, also when PC Pulse starts with
  Windows, and does not wait as a blinking button in the taskbar.
- The rights go to a small program of its own, `PCPulseSensorReader.exe` ("PC
  Pulse sensor reader" in the prompt), not to the dashboard. The reader has no
  window, takes no input, writes no files, sends its readings to the dashboard
  and ends with it.
- Nothing is set up that could start the reader without the prompt.
- If the reader can't be started, or stops while PC Pulse runs, a notification
  says so and the two temperatures go back to a dash.

The reader is compiled to native code and has no .NET runtime in it, so the
settings that can make a .NET program load other code as it starts (environment
variables of your account, for one) mean nothing to it.

### What is read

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
- **The CPU's fan**, on a Lenovo desktop PC, is asked from the PC's firmware
  every other second, through the interface Lenovo puts in Windows for its own
  programs (the WMI class `LENOVO_GAMEZONE_DATA`), which Windows lets only
  administrators use. It needs no driver. Of that interface's methods the
  reader calls two, and both only read: the list of fans and one fan's speed.
  Until the reader runs, the CPU and Temperatures pages show the fan's digits
  unlit with "Needs administrator".
- **Memory** modules are not read and have no row; many have no sensor.

### Why only from Program Files

PC Pulse only asks for administrator rights from a folder that only
administrators can change, such as `C:\Program Files\PC Pulse`. Anywhere else,
a program running as you could replace the reader or the files beside it, and
that is what you would then approve at the prompt.

So PC Pulse looks first: at its folder, at every file in it, and at the folders
above it. Each must belong to Windows or the Administrators group, and nobody
else may be allowed to change it. If one fails, PC Pulse asks for nothing, says
why in a notification, and the two temperatures stay a dash; `app.log` names
the file or folder.

## The settings file

The settings are kept in `%LOCALAPPDATA%\PCPulse\settings.json`. If that file
can't be read (a slip while editing it by hand, say), PC Pulse starts with its
defaults, says so in a notification and first copies the file to
`settings.json.unreadable` beside it, so nothing in it is lost.

The file can be edited by hand, with PC Pulse closed (Quit in the tray menu):

```jsonc
{
  "theme": "System",              // or "Light", "Dark"
  "displayId": "HJP7000",         // a monitor's hardware id, or "primary"
  "displayAt": { "x": -1920, "y": 0 },  // that display's corner, to tell two monitors of one model apart; may be left out
  "fullScreen": true,             // false: an ordinary window
  "window": { "x": 312, "y": 184, "width": 1296, "height": 759 },  // where that window was left, in pixels; may be left out
  "diskNumber": 1,                // the Disk card's disk; leave out for the disk Windows is on
  "networkAdapterId": null,       // the Network card's adapter; null for all together
  "temperatures": {               // ranges set by hand, in whole °C; leave out what is the device's own
    "cpu": { "start": 40, "warning": 80 },                  // "start": where the bar and graph begin, 0 to 40 (20 if left out)
    "gpu": {},                                              // "warning", "critical": never above the device's own limit
    "ssd": {},
    "hardDrive": { "start": 30, "warning": 45, "critical": 55 }  // a hard drive's critical level may go up to 70
  },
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

## Command line

The display and the theme are chosen in the settings. For one run, the command
line wins over them.

### Where and how it opens

```powershell
PCPulse.exe                      # the display in the settings; at first the 7-inch HJ070NA panel (HJP7000)
PCPulse.exe --display RTK2277    # another monitor, by hardware id
PCPulse.exe --display primary    # the primary display
PCPulse.exe --windowed           # an ordinary window for this run (1280×720 unless it was left elsewhere)
PCPulse.exe --theme light        # light or dark, whatever the settings say
PCPulse.exe --page cpu           # open on a page: cpu, memory, gpu, disk, network, temperatures or clock
PCPulse.exe --open-settings      # open the settings at the start
PCPulse.exe --open-settings --settings-section alarms   # on one of their pages: schedule, alarms, clocks, appearance, dashboard or temperatures
```

### Trying things without changing your own

```powershell
PCPulse.exe --settings C:\Temp\test-settings.json    # another settings file
PCPulse.exe --startup-key Software\PCPulseTest       # a registry key of its own, under your account, for the Start with Windows switch
```

### Pictures of the dashboard

`--snapshot` saves a picture of the dashboard. It also works while the PC is
locked or the display is off, when a screen capture would be black. With
`--page` or `--open-settings` the picture is of that page; an alarm's window
that is open gets one too (`pulse-alarm.png`).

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
PCPulse.exe --mouse-on "Tokyo clock" --snapshot C:\Temp\pulse.png    # a world clock, by its name
```

To see a world clock dragged to another place without a hand on the mouse:
`--drag-clock` picks it up a second and a half after starting, holds it over
its new place for three seconds and lets it go, which saves the order. It works
on the dashboard, on the Progressive Day page and on the settings' World clocks
page, whichever is showing. `--focus-on` puts the keyboard on a button.

```powershell
PCPulse.exe --drag-clock 3-1 --snapshot C:\Temp\pulse.png --snapshot-after 3    # the third clock on its way to the first place
PCPulse.exe --open-settings --settings-section clocks --drag-clock 1-2             # the same in the settings
PCPulse.exe --drag-clock 2-2                                                      # pressed and let go where it is: the page opens
PCPulse.exe --open-settings --settings-section clocks --focus-on "Move the Tokyo clock"
```

### Simulated readings

```powershell
# A hot PC without heating one: degrees added to every temperature that is read
PCPulse.exe --add-degrees 50

# A fan at a speed of your choosing, in revolutions per minute; the GPU's also
# with its share of full speed in percent
PCPulse.exe --cpu-fan 2350 --gpu-fan 2950,92

# A busy connection without filling yours: megabits per second added to what is
# received; from 85 the Network card blinks
PCPulse.exe --add-mbps 90

# The Progressive Day panel at another time of day or week: its clock starts at
# a local time and runs on from there
PCPulse.exe --clock-time 2026-06-17T12:20:00           # a Wednesday, during the lunch break of the schedule above
PCPulse.exe --clock-time 2026-06-17T14:59:50           # ten seconds before the 15:00 alarm above
PCPulse.exe --clock-time 2026-06-17T14:59:50 --mute    # the same, without the alarm's sound (or Test sound's)
```

## Logs

Both are in `%LOCALAPPDATA%\PCPulse`:

- `crash.log`: unhandled exceptions. That includes those in work the window's
  thread takes from its queue or a timer, and those on the app's other threads,
  which Windows would otherwise end the program for without a word.
- `app.log`: problems the app survives, such as a performance counter that
  can't be read.

## Building from source

**Requirements:**

- To build: .NET SDK 11.0.101 or later (see `global.json`). The Windows App SDK
  and Windows SDK build tools come from NuGet.
- To publish: also Visual Studio's "Desktop development with C++" tools (the
  Build Tools edition is enough), which .NET needs to compile the sensor reader
  to native code. Building and testing work without them.

```powershell
# Debug build
dotnet build src/PCPulse.App
src/PCPulse.App/bin/Debug/net11.0-windows10.0.26100.0/win-x64/PCPulse.exe

# Unit tests, plus live checks of every collector on this machine
dotnet test PCPulse.slnx

# Release: the folder to ship, with PCPulse.exe and PCPulseSensorReader.exe inside
dotnet publish src/PCPulse.App -c Release -r win-x64 -o publish/win-x64

# Copy that folder to C:\Program Files\PC Pulse (one administrator prompt, for the copy).
# Needed for "All temperature sensors" only; see Install and remove.
pwsh tools/Install-PCPulse.ps1

# Smoke test a build (PC Pulse must not already be running).
# Add -Windowed on a PC without the dashboard's display.
pwsh tools/Test-Smoke.ps1 -Exe publish/win-x64/PCPulse.exe

# The zip to hand out: tests, a clean Release build, artifacts/PCPulse-<version>-win-x64.zip
pwsh tools/New-Release.ps1
```

`tools/New-Release.ps1` takes the version from `Directory.Build.props`, or from
`-Version 1.3.0`; `-Smoke` also runs the smoke test on the build before zipping
it. It writes the zip's SHA-256 beside it and makes no tag and no GitHub release.

The app icon (`src/PCPulse.App/Assets/PCPulse.ico` and `.png`) is generated by
`tools/Make-AppIcon.ps1` from the Progressive Day mini-bar design.

PC Pulse was built one feature per step; [docs/ROADMAP.md](docs/ROADMAP.md) has
all 16 steps, what to check after each, and the changes made since.

## How it works

### Monitoring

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
The CPU's and each GPU's sensor also carry the speed of the fan that cools the
device (`sensor.Fan`): revolutions per minute, the share of full speed where
the source knows it, or that reading it needs administrator rights.

### Clock logic

`src/PCPulse.Clock` is a C# port of `clock.mjs` from the Progressive Day
browser extension: how far through the day or the working shift it is, the
timeline's blocks and its scale, alarms, the wording of time left and the
line an alarm's notification carries (from the extension's `toolbar.mjs`).
`AlarmWatcher` beside it decides when an alarm rings, as the extension's
`alarms.mjs` does. It has no UI and takes the time zone as a parameter.

To be sure it answers as the extension does, `tests/PCPulse.Clock.Tests/Parity`
holds the extension's JavaScript, a script that runs it for a spread of
moments, schedules and time zones (the days the clocks change among them), and
the answers it gave; the tests compare the port with those answers to the last
digit. See the README in that folder for following a change in the extension.

## Project layout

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
