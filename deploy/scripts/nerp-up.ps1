# =============================================================================
# NERP Enterprise V3 (.NET 8 + PostgreSQL 16) Docker Launcher (Windows PowerShell)
# Closes BUG-P0-42: targets V3 docker-compose.prod.yml / docker-compose.cloud.yml.
#
# Examples:
#   .\deploy\scripts\nerp-up.ps1 -Mode prod -Build
#   .\deploy\scripts\nerp-up.ps1 -Mode cloud -BackupCron -BindMount
#   .\deploy\scripts\nerp-up.ps1 -Action down -Mode cloud
# =============================================================================
param(
    [ValidateSet("prod", "cloud")]
    [string]$Mode = "prod",

    [ValidateSet("up", "down", "logs", "ps", "config")]
    [string]$Action = "up",

    [switch]$BackupCron,
    [switch]$BindMount,
    [switch]$Secrets,
    [switch]$Build
)

$ErrorActionPreference = "Stop"
$RootDir = Resolve-Path (Join-Path $PSScriptRoot "..\..")
Set-Location $RootDir

$ComposeArgs = @("compose")
switch ($Mode) {
    "prod"  { $ComposeArgs += @("-f", "docker-compose.prod.yml") }
    "cloud" { $ComposeArgs += @("-f", "docker-compose.cloud.yml") }
}

if ($BackupCron) { $ComposeArgs += @("-f", "deploy/overrides/compose.backup-cron.yaml") }
if ($BindMount) {
    $DataDir = if ($env:NERP_DATA_DIR) { $env:NERP_DATA_DIR } else { "./data" }
    New-Item -ItemType Directory -Force -Path "$DataDir/pgdata", "$DataDir/wal_archive", "$DataDir/backups" | Out-Null
    $ComposeArgs += @("-f", "deploy/overrides/compose.bind-mount-data.yaml")
}
if ($Secrets) { $ComposeArgs += @("-f", "deploy/overrides/compose.secrets.yaml") }

Write-Host "[NERP V3] Mode=$Mode Action=$Action" -ForegroundColor Cyan
switch ($Action) {
    "up" {
        $UpArgs = $ComposeArgs + @("up", "-d")
        if ($Build) { $UpArgs += "--build" }
        & docker @UpArgs
        & docker @($ComposeArgs + @("ps"))
    }
    "down"   { & docker @($ComposeArgs + @("down")) }
    "logs"   { & docker @($ComposeArgs + @("logs", "-f", "--tail=100")) }
    "ps"     { & docker @($ComposeArgs + @("ps")) }
    "config" { & docker @($ComposeArgs + @("config")) }
}
