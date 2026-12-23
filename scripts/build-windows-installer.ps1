<#
.SYNOPSIS
    Builds a self-contained Windows x64 Inno Setup (.exe) installer for NERP Enterprise V3 WPF Desktop.
.DESCRIPTION
    1. Publishes NERP.Desktop.Wpf as self-contained win-x64 (.NET 8 Desktop Runtime included).
    2. Optionally signs binaries with Authenticode if NERP_CODESIGN_PFX and NERP_CODESIGN_PASSWORD env vars are set.
    3. Compiles installer/windows/NERP.Desktop.Wpf.iss using Inno Setup 6 (ISCC.exe).
    4. Generates SHA-256 integrity checksum file (*.sha256.txt).
#>
[CmdletBinding()]
param(
    [string]$Version = "3.0.0-rc.1",
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$TimestampServer = "http://timestamp.digicert.com"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$WpfProject = Join-Path $RepoRoot "src\NERP.Desktop.Wpf\NERP.Desktop.Wpf.csproj"
$PublishDir = Join-Path $RepoRoot "artifacts\publish\$Runtime"
$InstallerOutDir = Join-Path $RepoRoot "artifacts\installer"
$IssScript = Join-Path $RepoRoot "installer\windows\NERP.Desktop.Wpf.iss"

function Invoke-OptionalCodeSign {
    param([string]$TargetFile)

    $pfxPath = $env:NERP_CODESIGN_PFX
    $pfxPass = $env:NERP_CODESIGN_PASSWORD

    if ([string]::IsNullOrWhiteSpace($pfxPath)) {
        Write-Host "[SIGN] NERP_CODESIGN_PFX not set — skipping Authenticode signing for $(Split-Path -Leaf $TargetFile)." -ForegroundColor Yellow
        return
    }

    if (-not (Test-Path $pfxPath)) {
        throw "Code signing PFX file not found at path specified by NERP_CODESIGN_PFX."
    }

    $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if (-not $signtool) {
        throw "signtool.exe not found in PATH. Install Windows SDK Signing Tools."
    }

    Write-Host "[SIGN] Signing $(Split-Path -Leaf $TargetFile)..." -ForegroundColor Cyan
    & $signtool.Source sign /f $pfxPath /p $pfxPass /fd SHA256 /tr $TimestampServer /td SHA256 $TargetFile
    if ($LASTEXITCODE -ne 0) {
        throw "signtool.exe failed with exit code $LASTEXITCODE."
    }
}

Write-Host "=== NERP Enterprise V3 — Windows Installer Build ($Version / $Runtime) ===" -ForegroundColor Green

if (Test-Path $PublishDir) {
    Remove-Item -Recurse -Force $PublishDir
}
New-Item -ItemType Directory -Force -Path $PublishDir | Out-Null
New-Item -ItemType Directory -Force -Path $InstallerOutDir | Out-Null

# 1. Self-contained publish (bundles .NET 8 Desktop Runtime)
Write-Host "[1/4] Publishing self-contained WPF Desktop ($Runtime)..." -ForegroundColor Cyan
dotnet publish $WpfProject `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:Version=$Version `
    -p:PublishReadyToRun=true `
    -p:IncludeNativeLibrariesForSelfExtract=true `
    -o $PublishDir

if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE."
}

# 2. Optional Authenticode signing of app binary
$AppExe = Join-Path $PublishDir "NERP.Desktop.Wpf.exe"
Invoke-OptionalCodeSign -TargetFile $AppExe

# 3. Locate Inno Setup Compiler (ISCC.exe)
$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    $candidates = @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
    )
    $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $found) {
        throw "Inno Setup 6 (ISCC.exe) not found. Install via 'winget install JRSoftware.InnoSetup' or 'choco install innosetup'."
    }
    $isccPath = $found
} else {
    $isccPath = $iscc.Source
}

Write-Host "[2/4] Compiling Inno Setup installer via $isccPath..." -ForegroundColor Cyan
& $isccPath "/DMyAppVersion=$Version" "/DPublishDir=$PublishDir" "/DOutputDir=$InstallerOutDir" $IssScript
if ($LASTEXITCODE -ne 0) {
    throw "ISCC.exe failed with exit code $LASTEXITCODE."
}

$SetupExe = Join-Path $InstallerOutDir "NERP-Enterprise-V3-Setup-$Version-$Runtime.exe"
if (-not (Test-Path $SetupExe)) {
    throw "Expected installer output not found: $SetupExe"
}

# 4. Optional Authenticode signing of Setup .exe + SHA-256 checksum
Write-Host "[3/4] Optional signing & generating SHA-256 checksum..." -ForegroundColor Cyan
Invoke-OptionalCodeSign -TargetFile $SetupExe

$hash = (Get-FileHash -Path $SetupExe -Algorithm SHA256).Hash.ToLowerInvariant()
$checksumFile = "$SetupExe.sha256.txt"
"$hash  $(Split-Path -Leaf $SetupExe)" | Set-Content -Path $checksumFile -Encoding ascii

Write-Host "[4/4] Installer build succeeded!" -ForegroundColor Green
Write-Host "  Setup EXE : $SetupExe"
Write-Host "  SHA-256   : $hash"
Write-Host "  Checksum  : $checksumFile"
