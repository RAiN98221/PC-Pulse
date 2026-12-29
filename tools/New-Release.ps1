<#
.SYNOPSIS
Makes the zip that ships: runs the unit tests, publishes a Release build into a
clean folder, and zips it as artifacts\PCPulse-<version>-<runtime>.zip with its
SHA-256 beside it.

.DESCRIPTION
The zip holds one folder, PCPulse, with PCPulse.exe, the sensor reader, the .NET
runtime and the Windows App SDK next to it, the third-party notices, the script
that copies it to Program Files and a short read-me. Nothing
has to be installed: unzip it anywhere and run PCPulse.exe. Debug symbols (.pdb)
stay out of the zip.

The version comes from Directory.Build.props unless -Version is given. This
script makes no tag and no GitHub release; it prints what is left to do.

.EXAMPLE
pwsh tools/New-Release.ps1
Tests, publishes and zips the version in Directory.Build.props.

.EXAMPLE
pwsh tools/New-Release.ps1 -Version 1.0.0 -Smoke
Builds version 1.0.0 and also smoke-tests the published exe on the dashboard's
display (PC Pulse must not be running; add -Windowed on a PC without that display).
#>
param(
    # The version to build, such as 1.0.0. Default: <Version> in Directory.Build.props.
    [string]$Version,
    [ValidateSet('win-x64', 'win-arm64')][string]$Runtime = 'win-x64',
    # Skip the unit tests (they also read this PC's real sensors and counters).
    [switch]$SkipTests,
    # Run tools/Test-Smoke.ps1 against the published exe before zipping.
    [switch]$Smoke,
    # With -Smoke: test the ordinary window instead of the full-screen dashboard.
    [switch]$Windowed
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent

if (-not $Version) {
    $Version = ([xml](Get-Content (Join-Path $root 'Directory.Build.props') -Raw)).Project.PropertyGroup.Version
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "'$Version' is not a version such as 1.0.0" }

$publish = Join-Path $root "publish\$Runtime"
$artifacts = Join-Path $root 'artifacts'
$stage = Join-Path $artifacts 'stage'
$zip = Join-Path $artifacts "PCPulse-$Version-$Runtime.zip"

function Invoke-Step($what, [scriptblock]$run) {
    Write-Host "== $what"
    & $run
    if ($LASTEXITCODE -ne 0) { throw "$what failed (exit code $LASTEXITCODE)" }
}

if (-not $SkipTests) {
    Invoke-Step 'Unit tests' { dotnet test (Join-Path $root 'PCPulse.slnx') -c Release --nologo -v quiet }
}

# A clean folder, so nothing from an older build ships by accident.
if (Test-Path $publish) { Remove-Item $publish -Recurse -Force }
Invoke-Step "Publish $Version for $Runtime" {
    dotnet publish (Join-Path $root 'src\PCPulse.App') -c Release -r $Runtime -o $publish "-p:Version=$Version" --nologo -v quiet
}
$exe = Join-Path $publish 'PCPulse.exe'
if (-not (Test-Path (Join-Path $publish 'PCPulseSensorReader.exe'))) { throw 'The sensor reader was not published beside PCPulse.exe' }
$built = (Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*$', ''
if ($built -ne $Version) { throw "PCPulse.exe says version $built, not $Version" }

if ($Smoke) {
    Write-Host '== Smoke test'
    $smokeArgs = @{ Exe = $exe; Shot = (Join-Path ([IO.Path]::GetTempPath()) 'pcpulse-release.png') }
    if ($Windowed) { $smokeArgs.Windowed = $true }
    $lines = & (Join-Path $PSScriptRoot 'Test-Smoke.ps1') @smokeArgs
    $failed = @($lines | Where-Object { $_ -like 'FAIL*' })
    $passed = @($lines | Where-Object { $_ -like 'PASS*' })
    if ($failed.Count -gt 0 -or $passed.Count -eq 0) {
        $failed | Write-Host
        throw "The smoke test failed: $($failed.Count) of $($failed.Count + $passed.Count) checks"
    }
    Write-Host "$($passed.Count) checks passed"
}

# The zip holds one folder, PCPulse, so unzipping doesn't scatter hundreds of files.
Write-Host '== Zip'
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$folder = Join-Path $stage 'PCPulse'
New-Item $folder -ItemType Directory -Force | Out-Null
Copy-Item (Join-Path $publish '*') $folder -Recurse
Get-ChildItem $folder -Recurse -Filter *.pdb | Remove-Item
Copy-Item (Join-Path $root 'THIRD-PARTY-NOTICES.md') $folder
Copy-Item (Join-Path $PSScriptRoot 'Install-PCPulse.ps1') $folder
@"
PC Pulse $Version

Run PCPulse.exe. Nothing has to be installed first; keep the files in this
folder together.

PC Pulse opens its dashboard on the 7-inch HJ070NA display when that is plugged
in, and waits for it otherwise. To use another screen, right-click the PC Pulse
icon in the notification area, choose Settings, then Dashboard > Screen. The
same window has the work schedule, alarms, world clocks, the theme and
"Start with Windows".

Your settings are kept in %LOCALAPPDATA%\PCPulse\settings.json.

"All temperature sensors" (the CPU's and hard drives' temperatures) needs
administrator rights, and PC Pulse only asks for them from a folder that only
administrators can change. To use it, right-click Install-PCPulse.ps1 in this
folder and choose "Run with PowerShell": it copies this folder to
C:\Program Files\PC Pulse (Windows asks for administrator rights once, for the
copy), and points "Start with Windows", if that is on, at the copy. Then run
PCPulse.exe from there. The CPU's temperature also needs the
PawnIO driver from pawnio.eu (the official signed edition, 2.2.0 or newer).

To remove PC Pulse: turn off "Start with Windows" in its settings, choose Quit
from its icon in the notification area, then delete this folder (from Program
Files: run Install-PCPulse.ps1 -Remove) and %LOCALAPPDATA%\PCPulse.

If you move this folder, turn "Start with Windows" off and on again.

Third-party notices: THIRD-PARTY-NOTICES.md
"@ | Set-Content (Join-Path $folder 'READ ME.txt') -Encoding utf8

if (Test-Path $zip) { Remove-Item $zip }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
$files = @(Get-ChildItem $folder -Recurse -File)
$size = ($files | Measure-Object Length -Sum).Sum
Remove-Item $stage -Recurse -Force

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $(Split-Path $zip -Leaf)" | Set-Content "$zip.sha256" -Encoding ascii

Write-Host ''
Write-Host ("PC Pulse {0} for {1}: {2} files, {3:N0} MB unzipped" -f $Version, $Runtime, $files.Count, ($size / 1MB))
Write-Host ("{0}  ({1:N0} MB)" -f $zip, ((Get-Item $zip).Length / 1MB))
Write-Host "SHA-256 $hash"
Write-Host ''
Write-Host 'Left to do by hand: commit, tag the commit (git tag v' -NoNewline
Write-Host "$Version), push the tag, and attach the zip to a GitHub release."
