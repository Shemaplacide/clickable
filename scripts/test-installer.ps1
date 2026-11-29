<#
.SYNOPSIS
    Installs, launches, upgrades and uninstalls Clickable on the current machine and checks each step.

.DESCRIPTION
    Used by GitHub Actions on a disposable Windows runner. It modifies the current user's installed apps,
    Start menu and settings, so only run it on a test machine or VM.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $Installer,
    [Parameter(Mandatory)] [string] $Version,
    [string] $ReportDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'artifacts\installer-test')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
New-Item -ItemType Directory -Force -Path $ReportDirectory | Out-Null

$installDir = Join-Path $env:LOCALAPPDATA 'Programs\Clickable'
$exe = Join-Path $installDir 'Clickable.exe'
$settingsDir = Join-Path $env:APPDATA 'Clickable'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{B8E3C1D2-5A47-4F6E-9C21-7D4E8A1F3B60}_is1'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$startMenuShortcut = Join-Path $env:APPDATA 'Microsoft\Windows\Start Menu\Programs\Clickable.lnk'
$results = [ordered]@{}

function Check([string] $Name, [bool] $Condition) {
    $results[$Name] = $Condition
    if ($Condition) { Write-Host "PASS  $Name" -ForegroundColor Green }
    else { Write-Host "FAIL  $Name" -ForegroundColor Red }
}

function Install-Clickable([string] $LogName) {
    $log = Join-Path $ReportDirectory $LogName
    $process = Start-Process $Installer -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', "/LOG=`"$log`"" -Wait -PassThru
    return $process.ExitCode
}

function Get-ClickableProcesses { @(Get-Process -Name 'Clickable' -ErrorAction SilentlyContinue) }

# 1. Fresh per-user install (no administrator rights requested).
Check 'Install exits with code 0' ((Install-Clickable 'install.log') -eq 0)
Check 'Clickable.exe installed under %LOCALAPPDATA%\Programs' (Test-Path $exe)
Check 'Built-in sound profiles installed' ((Get-ChildItem (Join-Path $installDir 'Assets\Sounds') -Directory).Count -eq 3)
Check 'Start menu shortcut created' (Test-Path $startMenuShortcut)
$entry = Get-ItemProperty $uninstallKey -ErrorAction SilentlyContinue
Check 'Listed in Installed apps (HKCU uninstall entry)' ($null -ne $entry)
if ($entry) {
    Check 'Installed apps shows name Clickable' ($entry.DisplayName -eq 'Clickable')
    Check "Installed apps shows version $Version" ($entry.DisplayVersion -eq $Version)
    Check 'Installed apps shows publisher SHEMA' ($entry.Publisher -eq 'SHEMA')
    Check 'Installed apps shows the app icon' ($entry.DisplayIcon -like '*Clickable.exe*')
}
$fileVersion = (Get-Item $exe).VersionInfo
Check "Clickable.exe file version is $Version" ($fileVersion.ProductVersion -like "$Version*")

# 2. Installed app passes its self-test (profiles, settings recovery, hook, audio, performance).
$selfTestReport = Join-Path $ReportDirectory 'self-test-installed.json'
$selfTest = Start-Process $exe -ArgumentList '--self-test', "`"$selfTestReport`"" -Wait -PassThru
Check 'Installed app self-test passes' ($selfTest.ExitCode -eq 0)

# 3. Normal launch, single instance, and clean exit.
Start-Process $exe -ArgumentList '--minimized' | Out-Null
Start-Sleep -Seconds 6
Check 'App is running after launch' ((Get-ClickableProcesses).Count -eq 1)
Check 'Settings file created in %APPDATA%\Clickable' (Test-Path (Join-Path $settingsDir 'settings.json'))
Start-Process $exe | Out-Null
Start-Sleep -Seconds 4
Check 'Second launch does not start a second instance' ((Get-ClickableProcesses).Count -eq 1)
$exitProcess = Start-Process $exe -ArgumentList '--exit' -Wait -PassThru
Start-Sleep -Seconds 2
Check '--exit stops the running app' (($exitProcess.ExitCode -eq 0) -and ((Get-ClickableProcesses).Count -eq 0))

# 4. Upgrade over a running copy: settings survive and the app is stopped first.
Set-Content (Join-Path $settingsDir 'marker.txt') 'keep me'
Start-Process $exe -ArgumentList '--minimized' | Out-Null
Start-Sleep -Seconds 5
Check 'Upgrade/reinstall over running app exits with code 0' ((Install-Clickable 'upgrade.log') -eq 0)
Start-Sleep -Seconds 2
Check 'Running app was stopped for the upgrade' ((Get-ClickableProcesses).Count -eq 0)
Check 'Settings survive the upgrade' ((Test-Path (Join-Path $settingsDir 'settings.json')) -and (Test-Path (Join-Path $settingsDir 'marker.txt')))

# 5. Uninstall removes the app, its startup entry and (when asked) its settings.
New-ItemProperty -Path $runKey -Name 'Clickable' -Value "`"$exe`" --autostart" -PropertyType String -Force | Out-Null
$uninstaller = Join-Path $installDir 'unins000.exe'
$uninstall = Start-Process $uninstaller -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/REMOVESETTINGS' -Wait -PassThru
Start-Sleep -Seconds 3 # The uninstaller finishes removing itself after the process exits.
Check 'Uninstall exits with code 0' ($uninstall.ExitCode -eq 0)
Check 'Program files removed' (-not (Test-Path $exe))
Check 'Start menu shortcut removed' (-not (Test-Path $startMenuShortcut))
Check 'Removed from Installed apps' (-not (Test-Path $uninstallKey))
Check 'Start with Windows entry removed' ($null -eq (Get-ItemProperty $runKey -Name 'Clickable' -ErrorAction SilentlyContinue))
Check 'Settings removed with /REMOVESETTINGS' (-not (Test-Path $settingsDir))

$results | ConvertTo-Json | Set-Content (Join-Path $ReportDirectory 'installer-test.json')
$failed = @($results.GetEnumerator() | Where-Object { -not $_.Value })
if ($failed.Count -gt 0) { throw "$($failed.Count) installer check(s) failed." }
Write-Host 'All installer checks passed.' -ForegroundColor Green
