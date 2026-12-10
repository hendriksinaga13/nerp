# =============================================================================
# NERP Docker Launcher (Windows PowerShell)
# Contoh:
#   .\deploy\scripts\nerp-up.ps1 -Mode local
#   .\deploy\scripts\nerp-up.ps1 -Mode lan -BackupCron -BindMount
#   .\deploy\scripts\nerp-up.ps1 -Mode vps -BackupCron -Secrets -Migrate
#   .\deploy\scripts\nerp-up.ps1 -Action down -Mode local
# =============================================================================
param(
    [ValidateSet("local", "lan", "vps")]
    [string]$Mode = "local",

    [ValidateSet("up", "down", "logs", "ps", "config")]
    [string]$Action = "up",

    [switch]$BackupCron,
    [switch]$BindMount,
    [switch]$Secrets,
    [switch]$Migrate,
    [switch]$Build
)

$ErrorActionPreference = "Stop"
$RootDir = Resolve-Path (Join-Path $PSScriptRoot "..\..")
Set-Location $RootDir

$ComposeArgs = @("compose")
switch ($Mode) {
    "local" { $ComposeArgs += @("-f", "pwd.yml") }
    "lan"   { $ComposeArgs += @("-f", "compose.yaml", "-f", "deploy/overrides/compose.noproxy.yaml") }
    "vps"   { $ComposeArgs += @("-f", "compose.yaml", "-f", "deploy/overrides/compose.https.yaml") }
}

if ($Mode -ne "local") {
    if ($BackupCron) { $ComposeArgs += @("-f", "deploy/overrides/compose.backup-cron.yaml") }
    if ($BindMount) {
        $DataDir = if ($env:NERP_DATA_DIR) { $env:NERP_DATA_DIR } else { "./data" }
        New-Item -ItemType Directory -Force -Path "$DataDir/pgdata", "$DataDir/backups" | Out-Null
        $ComposeArgs += @("-f", "deploy/overrides/compose.bind-mount-data.yaml")
    }
    if ($Secrets) { $ComposeArgs += @("-f", "deploy/overrides/compose.secrets.yaml") }
    if ($Migrate) { $ComposeArgs += @("-f", "deploy/overrides/compose.migrator.yaml") }
}

Write-Host "[NERP] Mode=$Mode Action=$Action" -ForegroundColor Cyan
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
