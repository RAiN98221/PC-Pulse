# PC Pulse roadmap

PC Pulse is built one feature per step. Every step ends with an app you can run
and check by hand, and with one commit. The design reference is the dashboard
mockup (claude.ai artifact "PC Pulse dashboard mockup v2", which replaced "PC
Pulse dashboard mockup" on 2026-12-28); when a step shows the mockup needs to
change, the mockup is updated first.

The main use is an always-open dashboard on a dedicated 7" display (HJ070NA,
monitor id `HJP7000`) running at 1920×1080.

| # | Feature | Check by hand when done |
|---|---|---|
| 1 ✅ | App shell: window, tray icon, single instance, publishable exe | — |
| 2 ✅ | Monitoring library: CPU, memory, GPU, disk, network and battery collectors adapted from PowerToys (MIT) | — |
| 3 ✅ | **Kiosk window**: borderless full screen on the 7" display, found by monitor id; reopens there, waits while it is unplugged and returns when it is plugged back in. Dark and light theme colours. The layout is drawn at 1920×1080 and scaled to the screen. | PC Pulse fills the 7" screen with empty card outlines. Unplug and replug the screen: it comes back there. |
| 4 ✅ | **Chart + CPU card**: one chart control for every page (smooth line, shaded area, end dot, labelled scale, grid lines). The CPU card with live usage, Avg / Peak, and the high-load blink. | A live CPU card that matches the mockup; it blinks under heavy load. |
| 5 ✅ | **Memory, GPU, Disk and Network cards** | All five usage cards update live. |
| 6 ✅ | **Temperatures without administrator rights**: GPU (NVIDIA driver) and the NVMe drive (storage temperature query); colour follows temperature; other sensors shown as unavailable. | GPU and Disk 1 temperatures appear and change colour as they warm up. |
| 7 ✅ | **Detail pages: navigation + CPU page**. Tap a card to open its page, back arrow to return; the big-graph page layout. | The CPU page with the large graph, per-core bars and top processes. |
| 8 ✅ | **Memory and GPU pages** | Both pages are live. |
| 9 ✅ | **Disk, Network and Temperatures pages**, with previous / next and "Set as default" (the default network adapter is the first thing kept in `%LOCALAPPDATA%\PCPulse\settings.json`). The Temperatures page shows what can be read without administrator rights; step 15 completes it. | Step through your disks and network adapters; the Temperatures card opens its page. |
| 10 ✅ | **Clock logic**: C# port of Progressive Day's `clock.mjs`, with parity tests against the JavaScript. No UI. | The tests pass. |
| 11 ✅ | **Progressive Day panel on the dashboard**: LCD digits, timeline blocks, Day / Workday switch, key, all workday states. Uses the default 9–17 schedule until step 13, or the one in the settings file. The settings (gear) button, "Set work hours" and the world clocks arrive with their steps (13, 14). | The panel matches the extension side by side. |
| 12 ✅ | **Clock details page and alarms**: banner, backlight, sounds. Alarms are set in the settings file until step 13 gives them a window. The world clocks on the page arrive with step 14. | An alarm set a minute ahead rings. |
| 13 ✅ | **Settings window** (from the tray, or the gear on the dashboard): schedule, alarms, theme, time format, which display, which disk and network, start with Windows. Saved in `%LOCALAPPDATA%\PCPulse`. An alarm also shows a notification and a small window on the main display. The World clocks section arrives with step 14, the temperature sensors switch with step 15. | Change shift hours and the dashboard follows; after a restart of Windows PC Pulse starts on the 7" screen. |
| 14 ✅ | **World clocks**: other time zones in the Progressive Day panel, between the reading and the local clock, each with a short name, LCD digits and a "Tomorrow" / "Yesterday" tag when its date differs. A "World clocks" section in Settings to add and remove them (name + Windows time zone, up to 4). They follow the 12 / 24-hour setting and daylight saving time. | Add Tokyo in Settings: it appears on the dashboard with the right time, and stays right across a daylight-saving change (check by setting the PC clock, or by starting PC Pulse with `--clock-time` just before one). |
| 15 ✅ | **Administrator temperatures**: the "All temperature sensors" switch; SATA drive through SMART; the CPU needs a kernel driver (decision below); memory is not listed. Temperatures page complete. | With the switch on, CPU and hard-drive temperatures appear. |
| 16 ✅ | **Release**: version 1.0.0, 2026-12-29, tagged `v1.0.0`. `tools/New-Release.ps1` makes the zip (tests, clean Release build, notices and a read-me inside, SHA-256 beside it); the zip is attached to the GitHub release by hand. Version 1.1.0 followed on 2026-12-30, tagged `v1.1.0`: the day shows outside work hours unless that is switched off. Version 1.2.0 the same day, tagged `v1.2.0`: the world clocks are dragged into another order, on the dashboard, on the Progressive Day page and in the settings. Version 1.3.0 the same day, tagged `v1.3.0`: temperature ranges in the settings, the CPU's and the GPU's fan speeds, and both disks and both network directions as readings on one level. | Install on a clean Windows user account and it works. |

✅ means built and tested by the automated checks; the "check by hand" column is
still worth doing on the real display.

## Why this order

- **The real screen first.** Step 3 puts PC Pulse on the 7" display, so every
  later step is judged at its real size.
- **One card end to end before the rest.** The chart control carries most of
  the visual risk; once the CPU card matches the mockup, steps 5–9 reuse it.
- **Monitoring before the clock.** The collectors already exist. The clock is a
  port that needs parity tests (step 10) before its UI (step 11).
- **Settings late.** Until step 13 everything runs on defaults (9–17 schedule,
  the Windows disk, all network adapters, system theme), which keeps earlier steps small.
- **World clocks after Settings.** They need the panel (step 11) to sit in and
  the settings window (step 13) to choose time zones in.
- **Administrator sensors last.** The one open decision lives there.

## Open decision (step 15)

CPU temperature on Windows needs a kernel driver. The common free one (WinRing0)
is flagged by Microsoft Defender as a known vulnerable driver.

**Decided 2026-12-23: PawnIO** (pawnio.eu), the signed driver LibreHardwareMonitor
moved to. Only administrators can open it and it only runs modules signed by its
author. PC Pulse does not install it: the user installs the official signed
edition (2.2.0 or newer). PC Pulse ships the official signed IntelMSR module and
reads two registers with it, the package temperature and its limit.

**How administrator rights are used.** Nothing starts elevated by itself. With
"All temperature sensors" on, the dashboard asks Windows to start a reader
through the administrator prompt, each time PC Pulse starts. Until 2026-12-23
the reader was a second copy of PC Pulse; it is now a program of its own,
`PCPulseSensorReader.exe`, compiled to native code (see After the plan). The reader takes no input, writes no files, sends its
readings to the dashboard over a pipe and ends with it. The dashboard never has
administrator rights. Hard drives are read from SMART data, once a minute, and
not while spun down.

Checked by hand on 2026-12-23 with PawnIO 2.2.0 installed: after Yes to Windows'
prompt the CPU and the SATA drive show their temperatures, and the reader ends
with the dashboard. Not yet checked by hand: the notice after answering No, and
that the hard drive still spins down while it is being watched.

Memory was dropped from the temperature list on 2026-12-23: nothing in PC Pulse
reads memory modules (it would take SMBus access, and many modules have no
sensor), so a row that could only ever show a dash was removed.

**Decided 2026-12-23: where PC Pulse is installed.** A program that asks for
administrator rights is only safe in a folder only administrators can write to.
PC Pulse checks that itself and asks for nothing from any other folder;
`tools/Install-PCPulse.ps1` copies a build to `C:\Program Files\PC Pulse`.

## After the plan

- **2026-12-23, review of the whole code.** A code and security review found two
  ways a program already running as the user could have got administrator
  rights through PC Pulse's prompt, and twelve bugs. All are fixed:
  - The reader with administrator rights is a separate program compiled to
    native code, so nothing in the user's environment can make it load other
    code, and PC Pulse.exe itself has no reader mode any more.
  - PC Pulse asks for administrator rights only from a folder that only
    administrators can change, and says so otherwise. `tools/Install-PCPulse.ps1`
    copies a build to Program Files.
  - A reader that can't be started or that stops is reported instead of leaving
    two dashes without a word, and a reader whose dashboard has gone notices
    within a second.
  - Full screen: the button works on its first press in the window PC Pulse
    opens when the dashboard's display is missing; "the main display" stays the
    chosen screen after a round trip; choosing a screen in the settings moves
    the ordinary window too; a window saved on a display with another scaling
    comes back at its own size.
  - Monitoring: histories start again after a view was hidden for a while;
    drives plugged in or removed are picked up; the Disk and Network pages
    remember the device, not its place in the list; sizes are written the same
    in every region.
  - Settings: a file that can't be read is kept as `settings.json.unreadable`
    and reported; a schedule written by hand without its days no longer stops
    the settings window from opening.
  - The smoke test's second launch uses the test's own settings and startup key.

- **2026-12-28, second design (v2).** One look for the whole app, taken from the
  Progressive Day panel and drawn first in the mockup "PC Pulse dashboard mockup
  v2" (thirteen boards): every reading is on seven-segment digits with its unlit
  segments faintly visible, labels are narrow bold capitals, and facts that
  don't change stay ordinary text.
  - Graphs are step graphs of the last minute (one step a second, dim scan
    lines, a dotted row at each quarter, a blinking square on the newest
    second); percentages keep the fixed 0 to 100 scale. Level bars replace the
    old bars. The smooth line and bar charts are gone.
  - The dashboard's cards, the six detail pages and the Progressive Day page are
    redrawn in it; the Temperatures page gives each readable sensor a graph of
    its own from 20 °C to its limit.
  - Settings are five pages of the dashboard (Schedule, Alarms, World clocks,
    Appearance, Dashboard) with their list at the left, not a window of their
    own. `--open-settings --settings-section <name>` opens one of them.
  - Checked by rendering each page from the app at 1920×1080 and measuring it
    against the mockup's render (within 1 to 2 px), by the unit tests and by
    the smoke test, which can now run beside a PC Pulse that is in use
    (`-Instance <name> -Windowed`).

- **2026-12-28, every processor numbered.** The CPU page writes each logical
  processor's number under its column, up to 28 of them; from 32 on every second
  or third, so the numbers keep clear of each other.
- **2026-12-28, under the mouse, and between views.** Whatever can be pressed
  shows it with the mouse on it: a button's face lightens and its edge takes the
  accent colour, as a card's does; the Progressive Day panel does the same for
  its reading; the header's icons, Day / Workday, the settings' sections, days,
  switches and theme get a backdrop. A page grows out of the card it was opened
  from while the overview fades past it, and shrinks back into it, in 100 ms; with animations turned off in Windows views change at once.
  `--mouse-on <name>` shows a button under the mouse for a picture, since a test
  must not move the real mouse.
- **2026-12-28, the Network card in two halves.** Receiving and sending each have
  a graph of half the card's height, receiving above, in their own colours, their
  scales too. Each has its own unit and scale, from its own peak of the last
  minute, and the scale ends just above that peak, as Task Manager's does (a
  peak of 262 Kbps gives 300, not 400), so the peak fills three quarters of its
  half or more. The peak is the highest second that is drawn, not the highest
  half-second sample, which the graph never shows, and for the scale only the
  newest 20 seconds count: it comes down 20 seconds after a burst and not 60,
  and a burst older than that is drawn cut off at the top until it leaves. The scale's numbers carry the
  letter of their unit (`800K`, `2.4M`), since it changes with the traffic, and
  the peaks under the graphs are written with their units. The Network
  page's large graph followed later the same day (see "the pages catch up").
- **2026-12-29, the day outside work hours.** "Show the day after work" is now
  "Show the day outside work hours": with it on, Workday mode also shows the day
  before the shift begins (tagged Before work), which the extension does not. When
  the shift begins or ends the timeline moves over to its new range by itself, with
  the same zoom as a press of Day or Workday.
  Since 2026-12-30 the switch is on unless it is switched off: it was off in new
  settings, so the shift's scale stayed after work.
- **2026-12-29, the other disk on the Disk card.** A PC with a second disk shows
  that one's active time too: the card is titled Disks, and its graph is two halves, as on the Network
  card, the card's own disk above in its colour and the other below in light
  blue, with the other's kind, letters and reading at the top right and both
  averages under the graphs. With more than two disks it is the first other one;
  the rest are on the Disk page.
- **2026-12-29, a lighter dashboard.** PC Pulse itself used about 47% of one
  processor with the overview showing; it now uses about 11% (CPU page 35% to 8%,
  Progressive Day page 43% to 6%, settings 18% to 3%). Most of it was the fades:
  an animation that never ends has WinUI draw the whole window again for every
  frame of the display, so the blinking squares, the hot rows, a card's warning
  tint, the current block and the clock's backlight now take their opacity from
  one timer, 12 steps a second, that stops while the window is hidden. The rest
  was drawing: the seven-segment digits and the graphs were handed to XAML as one
  object for every segment, rectangle and point; each is now one geometry read
  from text, and only when it has changed. Nothing under the settings is redrawn.
- **2026-12-29, Explorer restarting.** PC Pulse stopped whenever Windows Explorer
  restarted: the tray icon's text is set with every sample, and that fails while
  there is no notification area. It is now left for the next sample, and the text
  is only set when it changes.
- **2026-12-29, a slimmer time scale.** On the dashboard the timeline's blocks
  are 32 px high in place of 52, and the row under them is there only for the
  day's shift line, so the panel no longer keeps an empty band under the
  workday's blocks. The panel is 236 px high with the workday and 258 px with
  the day (it was 280 px), and the cards' graphs take the room it gives up. The
  Progressive Day page followed later the same day (see "the pages catch up").
- **2026-12-29, the Network card's warning.** The card blinked at 85% of the
  adapter's link speed, which on a 1 Gbps link to the router is 850 Mbps and is
  never reached on a line of 100 Mbps. It now measures against 100 Mbps, or the
  link speed where that is lower.
- **2026-12-29, the pages catch up.** The Progressive Day page has the
  dashboard's 32 px blocks. The Network page's graph is two halves like the
  card's, receiving above and sending below, each with its own unit and a scale
  from the newest 20 seconds, and its Utilization is of the 100 Mbps the
  connection carries (or of a slower link), no longer of the adapter's link. The
  Disk page describes each disk beside the graph by its kind, model and size,
  and under its own disk the PC's other disks, up to two, with what each is
  doing now and how full its volumes are.
- **2026-12-29, before the release.** The administrator prompt is asked for in
  the dashboard's name with the dashboard in front, so that it opens in front
  when PC Pulse starts with Windows. A copy that runs from a folder others than
  administrators can change says on the Dashboard page of its settings that it
  will never ask for those rights. `Install-PCPulse.ps1` points an existing
  "Start with Windows" entry at the installed copy, and `-Remove` takes away one
  that pointed there. A graph draws its newest second apart from the minute
  before it, so the sample in the middle of a second redraws only that. Errors
  in work taken from the window's queue or a timer, and on the app's other
  threads, are written to `crash.log` before Windows ends the program for them.
  `--add-mbps` simulates a busy connection, as `--add-degrees` does a hot PC.
  The smoke test now waits until a copy it stopped has let go of its
  "only one copy" lock, which outlives the process by some 60 ms: a copy started
  in that moment exited at once, and two runs in four had stopped there.
- **2026-12-30, temperature ranges in the settings.** The settings have a sixth
  page, Temperatures: for the CPU, the GPU, SSDs and hard drives it sets where
  the temperature bar and graph start (20 °C until changed, 0 to 40 in steps of
  five) and from which temperature the device is shown as warning and as
  critical. Left on Auto, the levels are the device's own, as before. A level
  can be lowered, not raised past the limit the device reports (hard drives,
  which report none, up to 70 °C). The Temperatures page marks a device whose
  range was changed. In version 1.3.0.
- **2026-12-30, fan speeds.** The CPU's and the GPU's rows of the Temperatures
  card say how fast the device's fan turns, and the CPU, GPU and Temperatures
  pages have it as a reading beside the temperature, in the temperature's
  colour. An NVIDIA GPU's fans are
  read from the driver without administrator rights (the fastest of them, with
  its share of full speed). The CPU's fan is read by the sensor reader from
  Lenovo's own interface on Lenovo desktop PCs; other PCs show no CPU fan.
  `--cpu-fan` and `--gpu-fan` set a fan's speed for a picture. In version
  1.3.0.
- **2026-12-30, both disks on one level.** On the Disks card of a PC with two
  disks the other disk's reading was a small one at the top right. Both are now
  large digits side by side, each in its graph's colour with the disk's drive
  letters, kind and size beside it; the model is on the Disk page only. The
  Network card follows: receiving and sending side by side, each behind its
  arrow, where sending was a small reading at the top right; the adapter's
  name and its link speed took that place, and the kind of connection is on
  the Network page only. In version 1.3.0.
- **2026-12-23, any screen.** PC Pulse no longer has a taskbar button (the tray
  icon is enough), and the dashboard can leave full screen: a button in the
  Progressive Day panel's header, the tray menu and F11 switch between full
  screen and an ordinary window that can be moved to any display. Entering full
  screen fills the display the window is on. Both the choice and the window's
  place are remembered.
- **2026-12-23, warning in yellow.** A temperature past its warning level is yellow
  (amber in the light theme), only that device's row blinks, not the whole
  Temperatures card, and a device at its limit has a red tint behind its row.
- **2026-12-23, hard-drive temperature.** The reader asks a SATA drive for its
  SMART data with an ATA pass-through command first and with the older SMART
  request only where that fails. On this PC the Intel SATA driver refused the
  older request (error 1117) although the drive was awake and SMART was on, so
  the hard drive's row had gone back to a dash.
- **2026-12-23, memory modules.** The Memory page lists every memory slot with
  the module in it: size, speed, maker and part number, read from the firmware's
  SMBIOS table (no administrator rights). The list replaces the Speed, Slots
  used and Form factor tiles; Hardware reserved is its last line. Windows has no
  figure for how much of each module is in use, so that is not shown.
