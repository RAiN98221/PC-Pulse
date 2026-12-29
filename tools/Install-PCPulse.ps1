<#
.SYNOPSIS
Copies PC Pulse into Program Files, a folder only administrators can change, or
removes it from there.

.DESCRIPTION
PC Pulse runs from any folder. Only its "All temperature sensors" switch needs
more: before it asks Windows for administrator rights, PC Pulse checks that
nobody but an administrator could have changed its files, and a folder of your
own (Downloads, Documents, a build folder) fails that check.

This script copies a PC Pulse folder to "C:\Program Files\PC Pulse". Windows
asks for administrator rights once, for the copy; the script starts nothing
with those rights and sets nothing up: no service, no scheduled task. Your
settings stay in %LOCALAPPDATA%\PCPulse.

One thing besides the folder is looked at, without administrator rights: if
"Start with Windows" is on for another copy of PC Pulse, that entry of your own
(the PCPulse value of your Run key) is pointed at the installed copy, so that
Windows starts the copy that can ask for administrator rights. An entry that
isn't there is not made, and one you turned off stays off. Removing PC Pulse
takes away an entry that pointed at the removed copy.

Quit PC Pulse first if it is running from Program Files (its files can't be
replaced while it runs). Afterwards start "C:\Program Files\PC Pulse\PCPulse.exe"
yourself.

What is copied is whatever is in the source folder when you answer the prompt,
so install from a build or a zip you trust.

.EXAMPLE
pwsh tools/Install-PCPulse.ps1
From the repository: installs the build in publish\win-x64.

.EXAMPLE
powershell -File Install-PCPulse.ps1
From the unzipped PCPulse folder: installs that folder.

.EXAMPLE
pwsh tools/Install-PCPulse.ps1 -Remove
Deletes "C:\Program Files\PC Pulse". Settings and logs are left alone.
#>
param(
    # The folder with PCPulse.exe in it. Default: this script's folder if PC Pulse
    # is in it (the zip), or else publish\win-x64 of the repository.
    [string]$From,
    # Delete the installed folder instead of copying to it.
    [switch]$Remove,
    # Used by the script itself for its second run, with administrator rights.
    [switch]$Elevated,
    # The key of your registry that holds the "Start with Windows" entry. Only for trying this out.
    [string]$StartupKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
)
$ErrorActionPreference = 'Stop'

$target = Join-Path $env:ProgramFiles 'PC Pulse'
$needed = 'PCPulse.exe', 'PCPulseSensorReader.exe'
# Exit codes of the run with administrator rights.
$problems = @{
    2 = "PC Pulse is running from $target. Choose Quit in its tray menu, then run this again."
    3 = "The source folder has no $($needed -join ' and ') in it."
    4 = "$target exists but doesn't hold PC Pulse; it was left alone."
}

if (-not $From) {
    $From = if (Test-Path (Join-Path $PSScriptRoot 'PCPulse.exe')) { $PSScriptRoot }
            else { Join-Path (Split-Path $PSScriptRoot -Parent) 'publish\win-x64' }
}

function Test-Administrator {
    $me = [Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()
    $me.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
}

function Test-Running {
    foreach ($process in Get-Process PCPulse, PCPulseSensorReader -ErrorAction SilentlyContinue) {
        if ($process.Path -and $process.Path.StartsWith($target + '\', [StringComparison]::OrdinalIgnoreCase)) { return $true }
    }
    $false
}

# "Start with Windows" is a value of the user's own Run key, which PC Pulse writes from its
# settings. After an install, an entry for another copy is pointed at the installed one; after a
# removal, an entry for the removed copy is taken away. Returns what was done, in words, or nothing.
function Update-StartupEntry {
    param([string]$Key, [string]$Installed, [switch]$Removed)
    $name = 'PCPulse'
    $entry = Get-ItemProperty -Path $Key -Name $name -ErrorAction SilentlyContinue
    if (-not $entry) { return }
    $command = [string]$entry.$name
    $path = $command.Trim().Trim('"')
    $isInstalled = [string]::Equals($path, $Installed, [StringComparison]::OrdinalIgnoreCase)
    if ($Removed) {
        if ($isInstalled) {
            Remove-ItemProperty -Path $Key -Name $name
            return '"Start with Windows" pointed at the removed copy, so that entry was taken away.'
        }
        return
    }
    # Only an entry that names a PCPulse.exe is PC Pulse's own.
    if ($isInstalled -or (Split-Path $path -Leaf) -ne 'PCPulse.exe') { return }
    Set-ItemProperty -Path $Key -Name $name -Value ('"{0}"' -f $Installed)
    "`"Start with Windows`" pointed at $path; it now starts the installed copy."
}

# The part that needs administrator rights: nothing but this folder is touched.
function Invoke-Install {
    if (Test-Running) { return 2 }
    if (Test-Path $target) {
        $holdsPulse = Test-Path (Join-Path $target 'PCPulse.exe')
        $isEmpty = -not (Get-ChildItem $target -Force | Select-Object -First 1)
        if (-not $holdsPulse -and -not $isEmpty) { return 4 }
    }

    if (-not $Remove) {
        foreach ($name in $needed) { if (-not (Test-Path (Join-Path $From $name))) { return 3 } }
    }

    # A clean folder, so nothing from an older version stays behind.
    if (Test-Path $target) { Remove-Item $target -Recurse -Force }
    if ($Remove) { return 0 }

    New-Item $target -ItemType Directory | Out-Null
    Copy-Item (Join-Path $From '*') $target -Recurse -Exclude '*.pdb'

    # Owned by the Administrators group, with the access list Program Files hands down:
    # administrators and Windows may change the files, everyone else may read and run them.
    $icacls = Join-Path $env:SystemRoot 'System32\icacls.exe'
    & $icacls $target /setowner '*S-1-5-32-544' /T /C /Q | Out-Null
    & $icacls $target /reset /T /C /Q | Out-Null
    0
}

if ($Elevated) {
    if (-not (Test-Administrator)) { exit 1 }
    $code = 1
    try { $code = Invoke-Install }
    catch { Write-Host $_ -ForegroundColor Red }
    if ($code -ne 0) {
        if ($problems.ContainsKey($code)) { Write-Host $problems[$code] -ForegroundColor Red }
        Read-Host 'Nothing more was done. Press Enter to close' | Out-Null
    }
    exit $code
}

$From = (Resolve-Path $From).Path
if (-not $Remove) {
    foreach ($name in $needed) {
        if (-not (Test-Path (Join-Path $From $name))) { throw "No $name in $From. Publish PC Pulse first, or name its folder with -From." }
    }
}
elseif (-not (Test-Path $target)) {
    Write-Host "PC Pulse is not installed in $target."
    exit 0
}
if (Test-Running) { throw $problems[2] }

if ($Remove) { Write-Host "Removing $target." }
else { Write-Host "Copying $From`n     to $target." }

if (Test-Administrator) {
    $code = Invoke-Install
}
else {
    Write-Host 'Windows now asks for administrator rights, for this copy only.'
    # The same execution policy this run has, so the second run isn't refused where this one was allowed.
    $arguments = @('-NoProfile', '-ExecutionPolicy', (Get-ExecutionPolicy), '-File', ('"{0}"' -f $PSCommandPath), '-From', ('"{0}"' -f $From), '-Elevated')
    if ($Remove) { $arguments += '-Remove' }
    try {
        $run = Start-Process (Get-Process -Id $PID).Path -ArgumentList $arguments -Verb RunAs -Wait -PassThru
        $code = $run.ExitCode
    }
    catch {
        Write-Host 'The administrator prompt was answered No; nothing was changed.'
        exit 1
    }
}

if ($code -ne 0) {
    if ($problems.ContainsKey($code)) { throw $problems[$code] }
    throw "It did not work (exit code $code)."
}

$exe = Join-Path $target 'PCPulse.exe'
$startup = $null
try { $startup = Update-StartupEntry -Key $StartupKey -Installed $exe -Removed:$Remove }
catch { Write-Host "The `"Start with Windows`" entry could not be looked at: $_" }

if ($Remove) {
    Write-Host 'Removed. Your settings and logs are still in %LOCALAPPDATA%\PCPulse.'
    if ($startup) { Write-Host $startup }
    exit 0
}

$version = (Get-Item $exe).VersionInfo.ProductVersion -replace '\+.*$', ''
Write-Host ''
Write-Host "PC Pulse $version is in $target."
Write-Host "Start it with: & '$exe'"
if ($startup) { Write-Host $startup }
