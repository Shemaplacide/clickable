<#
.SYNOPSIS
    Restores, builds, tests and packages Clickable for Windows x64.

.DESCRIPTION
    Produces, in the artifacts folder:
      Clickable-Setup-<version>-x64.exe      Inno Setup installer
      Clickable-<version>-x64-portable.zip   self-contained app folder
      SHA256SUMS.txt                         checksums for both
    Used by GitHub Actions and for local release builds. Requires the .NET 10 SDK and, for the
    installer, Inno Setup 6 (ISCC.exe).

.EXAMPLE
    pwsh scripts/build-release.ps1
.EXAMPLE
    pwsh scripts/build-release.ps1 -Version 1.0.1 -SkipInstaller
#>
[CmdletBinding()]
param(
    # Version number (major.minor.patch). Defaults to <Version> in Directory.Build.props.
    [string] $Version,
    [string] $Configuration = 'Release',
    [switch] $SkipTests,
    [switch] $SkipInstaller,
    # Optional code signing. Both must be provided; otherwise artifacts are left unsigned.
    [string] $CertificatePath,
    [string] $CertificatePasswordVariable = 'CLICKABLE_SIGNING_PASSWORD'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
$artifacts = Join-Path $root 'artifacts'
$publishDir = Join-Path $artifacts 'publish\Clickable'

function Invoke-Step([string] $Name, [scriptblock] $Command) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$Name failed (exit code $LASTEXITCODE)." }
}

function Find-InnoSetupCompiler {
    $command = Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($command) { return $command.Source }
    foreach ($candidate in @(
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
            "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
            "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")) {
        if (Test-Path $candidate) { return $candidate }
    }
    throw 'Inno Setup 6 (ISCC.exe) was not found. Install it from https://jrsoftware.org/isinfo.php or run with -SkipInstaller.'
}

function Find-SignTool {
    $kits = "${env:ProgramFiles(x86)}\Windows Kits\10\bin"
    $tool = Get-ChildItem $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
        Where-Object { $_.FullName -match '\\x64\\' } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $tool) { throw 'signtool.exe (Windows SDK) was not found.' }
    return $tool.FullName
}

function Invoke-Sign([string[]] $Files) {
    if (-not $CertificatePath) { return }
    $password = [Environment]::GetEnvironmentVariable($CertificatePasswordVariable)
    if (-not $password) { throw "Environment variable $CertificatePasswordVariable must hold the certificate password." }
    $signTool = Find-SignTool
    foreach ($file in $Files) {
        Invoke-Step "Sign $(Split-Path -Leaf $file)" {
            & $signTool sign /fd SHA256 /f $CertificatePath /p $password /tr 'http://timestamp.digicert.com' /td SHA256 $file
        }
    }
}

if (-not $Version) {
    [xml] $props = Get-Content (Join-Path $root 'Directory.Build.props')
    $Version = @($props.Project.PropertyGroup | ForEach-Object { $_.Version } | Where-Object { $_ })[0]
}
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Version '$Version' must look like 1.2.3." }
Write-Host "Building Clickable $Version ($Configuration)"

if (Test-Path $artifacts) { Remove-Item $artifacts -Recurse -Force }
New-Item -ItemType Directory -Path $artifacts | Out-Null

Invoke-Step 'Restore' { dotnet restore (Join-Path $root 'Clickable.slnx') }
Invoke-Step 'Build' { dotnet build (Join-Path $root 'Clickable.slnx') -c $Configuration --no-restore "-p:Version=$Version" }

if (-not $SkipTests) {
    Invoke-Step 'Test' {
        dotnet test (Join-Path $root 'Clickable.slnx') -c $Configuration --no-build `
            --logger 'trx;LogFileName=core-tests.trx' --logger 'console;verbosity=normal' `
            --results-directory (Join-Path $artifacts 'test-results')
    }
}

# Self-contained: the user does not need .NET installed. ReadyToRun shortens start-up time.
Invoke-Step 'Publish (win-x64, self-contained)' {
    dotnet publish (Join-Path $root 'src\Clickable.App\Clickable.App.csproj') -c $Configuration -r win-x64 `
        --self-contained true "-p:Version=$Version" -p:PublishReadyToRun=true -o $publishDir
}
Invoke-Sign @((Join-Path $publishDir 'Clickable.exe'))

$zipPath = Join-Path $artifacts "Clickable-$Version-x64-portable.zip"
Write-Host "==> Portable ZIP" -ForegroundColor Cyan
Compress-Archive -Path $publishDir -DestinationPath $zipPath -CompressionLevel Optimal

$packages = @($zipPath)
if (-not $SkipInstaller) {
    $iscc = Find-InnoSetupCompiler
    Invoke-Step 'Installer' {
        & $iscc "/DAppVersion=$Version" "/DSourceDir=$publishDir" "/DOutputDir=$artifacts" (Join-Path $root 'installer\Clickable.iss')
    }
    $installer = Join-Path $artifacts "Clickable-Setup-$Version-x64.exe"
    Invoke-Sign @($installer)
    $packages = @($installer) + $packages
}

# sha256sum-compatible format: "<hash>  <file name>"
$lines = foreach ($package in $packages) {
    $hash = (Get-FileHash $package -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $(Split-Path -Leaf $package)"
}
[IO.File]::WriteAllText((Join-Path $artifacts 'SHA256SUMS.txt'), (($lines -join "`n") + "`n"))

Write-Host ''
Write-Host 'Done:' -ForegroundColor Green
Get-ChildItem $artifacts -File | ForEach-Object { '  {0,-45} {1,8:N1} MB' -f $_.Name, ($_.Length / 1MB) }
