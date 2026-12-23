# Parity with the Progressive Day extension

`clock.mjs` and `alarms.mjs` are copied unchanged from the Progressive Day browser
extension (`progress-clock/` in RAiN98221/progressive-day, commit c111644).
`src/PCPulse.Clock` is their port to C#.

`generate.mjs` runs the JavaScript for a spread of moments, schedules and time
zones and writes what it answers to `vectors.json`. `ParityTests.cs` checks that
the port answers the same, to the last digit. The moments are fixed, so the file
comes out the same on any PC.

To follow a change in the extension: copy its new `clock.mjs` here, port the
change to `src/PCPulse.Clock`, then

```powershell
node generate.mjs > vectors.json      # in this folder, from cmd or Git Bash; Node 20 or later
dotnet test ../../PCPulse.Clock.Tests
```

(In PowerShell 5, `>` writes UTF-16; use `node generate.mjs | Set-Content -Encoding utf8 vectors.json`.)

When Node is installed, the tests also run `generate.mjs` and fail if its output
differs from `vectors.json`, so the file can't drift from the JavaScript beside it.
