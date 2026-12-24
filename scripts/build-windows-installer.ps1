<#
.SYNOPSIS
    Builds a Zero-Code Dual-Mode self-contained Windows x64 Inno Setup (.exe) installer
    bundling NERP.Desktop.Wpf AND NERP.Api (optional local server) + SHA-256 checksum.
    Closes BUG-P0-42: Authenticode signing uses Windows Certificate Store thumbprint (/sha1)
    or ephemeral CurrentUser PFX import via SecureString — NEVER passes /p <password> on CLI args.
#>
[CmdletBinding()]
param(
    [string]$Version = "3.1.1",
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [string]$DefaultServerUrl = "http://localhost:8080",
    [string]$TimestampServer = "http://timestamp.digicert.com"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$WpfProject = Join-Path $RepoRoot "src\NERP.Desktop.Wpf\NERP.Desktop.Wpf.csproj"
$ApiProject = Join-Path $RepoRoot "src\NERP.Api\NERP.Api.csproj"
$PublishDir = Join-Path $RepoRoot "artifacts\publish\$Runtime"
$ApiPublishDir = Join-Path $RepoRoot "artifacts\publish\api-$Runtime"
$InstallerOutDir = Join-Path $RepoRoot "artifacts\installer"
$IssScript = Join-Path $RepoRoot "installer\windows\NERP.Desktop.Wpf.iss"

function Invoke-OptionalCodeSign {
    param([string]$TargetFile)

    $thumbprint = $env:NERP_CODESIGN_THUMBPRINT
    $pfxPath = $env:NERP_CODESIGN_PFX
    $pfxPass = $env:NERP_CODESIGN_PASSWORD

    if ([string]::IsNullOrWhiteSpace($thumbprint) -and [string]::IsNullOrWhiteSpace($pfxPath)) {
        Write-Host "[SIGN] Neither NERP_CODESIGN_THUMBPRINT nor NERP_CODESIGN_PFX is set — skipping Authenticode signing for $(Split-Path -Leaf $TargetFile)." -ForegroundColor Yellow
        return
    }

    $signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue
    if (-not $signtool) {
        throw "signtool.exe not found in PATH. Install Windows SDK Signing Tools."
    }

    $importedThumbprint = $null
    try {
        if ([string]::IsNullOrWhiteSpace($thumbprint)) {
            if (-not (Test-Path $pfxPath)) {
                throw "Code signing PFX file not found at path specified by NERP_CODESIGN_PFX."
            }
            if ([string]::IsNullOrWhiteSpace($pfxPass)) {
                throw "NERP_CODESIGN_PASSWORD is required when importing NERP_CODESIGN_PFX into CurrentUser cert store."
            }

            $secPass = ConvertTo-SecureString -String $pfxPass -AsPlainText -Force
            $cert = Import-PfxCertificate -FilePath $pfxPath -CertStoreLocation "Cert:\CurrentUser\My" -Password $secPass
            $thumbprint = $cert.Thumbprint
            $importedThumbprint = $thumbprint
        }

        Write-Host "[SIGN] Signing $(Split-Path -Leaf $TargetFile) via CurrentUser cert store (SHA-256, zero CLI password)..." -ForegroundColor Cyan
        & $signtool.Source sign /sha1 $thumbprint /fd SHA256 /tr $TimestampServer /td SHA256 $TargetFile
        if ($LASTEXITCODE -ne 0) {
            throw "signtool.exe failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        if (-not [string]::IsNullOrWhiteSpace($importedThumbprint)) {
            Remove-Item -Path "Cert:\CurrentUser\My\$importedThumbprint" -DeleteKey -Force -ErrorAction SilentlyContinue
        }
    }
}

Write-Host "=== NERP Enterprise V3 — Zero-Code Dual-Mode Windows Installer Build ($Version / $Runtime) ===" -ForegroundColor Green

foreach ($dir in @($PublishDir, $ApiPublishDir)) {
    if (Test-Path $dir) { Remove-Item -Recurse -Force $dir }
    New-Item -ItemType Directory -Force -Path $dir | Out-Null
}
New-Item -ItemType Directory -Force -Path $InstallerOutDir | Out-Null

# 1. Self-contained publish WPF Desktop
Write-Host "[1/5] Publishing self-contained WPF Desktop ($Runtime)..." -ForegroundColor Cyan
dotnet publish $WpfProject -c $Configuration -r $Runtime --self-contained true -p:Version=$Version -p:PublishReadyToRun=true -p:IncludeNativeLibrariesForSelfExtract=true -o $PublishDir
if ($LASTEXITCODE -ne 0) { throw "WPF dotnet publish failed." }

# 2. Self-contained publish NERP.Api (for All-in-One mode)
Write-Host "[2/5] Publishing self-contained NERP.Api ($Runtime)..." -ForegroundColor Cyan
dotnet publish $ApiProject -c $Configuration -r $Runtime --self-contained true -p:Version=$Version -p:PublishReadyToRun=true -o $ApiPublishDir
if ($LASTEXITCODE -ne 0) { throw "API dotnet publish failed." }

Invoke-OptionalCodeSign -TargetFile (Join-Path $PublishDir "NERP.Desktop.Wpf.exe")
Invoke-OptionalCodeSign -TargetFile (Join-Path $ApiPublishDir "NERP.Api.exe")

# 3. Locate Inno Setup Compiler (ISCC.exe)
$iscc = Get-Command ISCC.exe -ErrorAction SilentlyContinue
if (-not $iscc) {
    $candidates = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "${env:ProgramFiles}\Inno Setup 6\ISCC.exe")
    $found = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $found) { throw "Inno Setup 6 (ISCC.exe) not found. Install via 'winget install JRSoftware.InnoSetup'." }
    $isccPath = $found
} else {
    $isccPath = $iscc.Source
}

Write-Host "[3/5] Compiling Dual-Mode Inno Setup installer via $isccPath (DefaultServerUrl=$DefaultServerUrl)..." -ForegroundColor Cyan
& $isccPath "/DMyAppVersion=$Version" "/DPublishDir=$PublishDir" "/DApiPublishDir=$ApiPublishDir" "/DOutputDir=$InstallerOutDir" "/DDefaultServerUrl=$DefaultServerUrl" $IssScript
if ($LASTEXITCODE -ne 0) { throw "ISCC.exe failed with exit code $LASTEXITCODE." }

$SetupExe = Join-Path $InstallerOutDir "NERP-Enterprise-V3-Setup-$Version-$Runtime.exe"
if (-not (Test-Path $SetupExe)) { throw "Expected installer output not found: $SetupExe" }

# 4. Optional Authenticode signing of Setup .exe + SHA-256 checksum
Write-Host "[4/5] Optional signing & generating SHA-256 checksum..." -ForegroundColor Cyan
Invoke-OptionalCodeSign -TargetFile $SetupExe

$hash = (Get-FileHash -Path $SetupExe -Algorithm SHA256).Hash.ToLowerInvariant()
$checksumFile = "$SetupExe.sha256.txt"
"$hash  $(Split-Path -Leaf $SetupExe)" | Set-Content -Path $checksumFile -Encoding ascii

Write-Host "[5/5] Zero-Code Dual-Mode Installer build succeeded!" -ForegroundColor Green
Write-Host "  Setup EXE : $SetupExe"
Write-Host "  SHA-256   : $hash"
Write-Host "  Checksum  : $checksumFile"
