<#
.SYNOPSIS
    Wave B Master Automation Script for Windows 10/11 (Online NuGet + WPF Build + Vulnerability Scan + Inno Setup .exe).
.DESCRIPTION
    Run this script on a Windows 10/11 machine with internet access, .NET 8 SDK, and Inno Setup 6 installed.
    Generates artifacts/installer/NERP-Enterprise-V3-Setup-<Version>-win-x64.exe, *.sha256.txt, and artifacts/wave-b-windows-evidence.txt.
#>
[CmdletBinding()]
param(
    [string]$Version = "3.0.0-rc.1",
    [string]$DefaultServerUrl = "http://localhost:8080"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$RepoRoot = (Resolve-Path (Join-Path $PSScriptRoot "..")).Path
$ArtifactsDir = Join-Path $RepoRoot "artifacts"
$EvidenceFile = Join-Path $ArtifactsDir "wave-b-windows-evidence.txt"
New-Item -ItemType Directory -Force -Path $ArtifactsDir | Out-Null

$log = [System.Collections.Generic.List[string]]::new()
$log.Add("=== NERP Enterprise V3 — Wave B Windows Verification Evidence ===")
$log.Add("Timestamp UTC : $([DateTimeOffset]::UtcNow.ToString('O'))")
$log.Add("Version       : $Version")
$log.Add("DefaultServer : $DefaultServerUrl")
$log.Add("Machine       : $env:COMPUTERNAME")

Write-Host "[1/5] Restoring & building NERP.Windows.sln (including NERP.Desktop.Wpf)..." -ForegroundColor Cyan
dotnet restore (Join-Path $RepoRoot "NERP.Windows.sln")
dotnet build (Join-Path $RepoRoot "NERP.Windows.sln") -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "NERP.Windows.sln build failed." }
$log.Add("[PASS] NERP.Windows.sln Release build succeeded (0 errors).")

Write-Host "[2/5] Restoring & building EF Core 8 + Npgsql (NERP.Persistence.Postgres)..." -ForegroundColor Cyan
$pgProj = Join-Path $RepoRoot "src\NERP.Persistence.Postgres\NERP.Persistence.Postgres.csproj"
dotnet restore $pgProj
dotnet build $pgProj -c Release --no-restore
if ($LASTEXITCODE -ne 0) { throw "NERP.Persistence.Postgres build failed." }
$log.Add("[PASS] NERP.Persistence.Postgres (EF Core 8 + Npgsql) online restore & build succeeded.")

Write-Host "[3/5] Running NuGet vulnerability scan (dotnet list package --vulnerable)..." -ForegroundColor Cyan
$vulnOutput = dotnet list (Join-Path $RepoRoot "NERP.Windows.sln") package --vulnerable --include-transitive 2>&1 | Out-String
$log.Add("--- Vulnerability Scan ---")
$log.Add($vulnOutput.Trim())

Write-Host "[4/5] Running full automated verification suite..." -ForegroundColor Cyan
dotnet run --project (Join-Path $RepoRoot "tests\NERP.Foundation.Checks\NERP.Foundation.Checks.csproj") -c Release --no-build
if ($LASTEXITCODE -ne 0) { throw "NERP.Foundation.Checks failed." }
$log.Add("[PASS] NERP.Foundation.Checks passed.")

Write-Host "[5/5] Building Self-Contained Inno Setup Windows Installer (.exe + SHA-256)..." -ForegroundColor Cyan
& (Join-Path $PSScriptRoot "build-windows-installer.ps1") -Version $Version -DefaultServerUrl $DefaultServerUrl
if ($LASTEXITCODE -ne 0) { throw "build-windows-installer.ps1 failed." }
$log.Add("[PASS] Self-contained Inno Setup installer & SHA-256 checksum generated.")

$log | Set-Content -Path $EvidenceFile -Encoding utf8
Write-Host "`nWave B Windows complete! Evidence saved to: $EvidenceFile" -ForegroundColor Green
