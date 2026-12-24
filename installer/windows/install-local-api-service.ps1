<#
.SYNOPSIS
    Zero-Code Local API Server & Secret Bootstrapper executed automatically by Inno Setup
    when the customer selects "Server + Client (All-in-One Kantor)".
    Binds strictly to loopback (127.0.0.1) by default and merges optional PostgreSQL
    configuration into %LOCALAPPDATA%\NERP.Enterprise.V3\server-secrets.json without CLI secret leaks.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ApiExePath,
    [int]$Port = 8080,
    [string]$BindAddress = "127.0.0.1"
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "SilentlyContinue"

$ServiceName = "NerpV3Api"
$LocalDataDir = Join-Path $env:LOCALAPPDATA "NERP.Enterprise.V3"
New-Item -ItemType Directory -Force -Path $LocalDataDir | Out-Null

# 1. Load existing server-secrets.json if present (preserve existing JWT secret & DB config)
$SecretsFile = Join-Path $LocalDataDir "server-secrets.json"
$jwtSecret = $null
$dbConnectionString = $null

if (Test-Path $SecretsFile) {
    try {
        $existing = Get-Content -Raw $SecretsFile | ConvertFrom-Json
        if ($existing.Nerp -and $existing.Nerp.Security -and $existing.Nerp.Security.JwtSecret) {
            $jwtSecret = [string]$existing.Nerp.Security.JwtSecret
        }
        if ($existing.Nerp -and $existing.Nerp.Database -and $existing.Nerp.Database.ConnectionString) {
            $dbConnectionString = [string]$existing.Nerp.Database.ConnectionString
        }
    } catch {}
}

# Generate machine-unique 48-byte random JWT secret if not already present (zero hardcoded secrets)
if ([string]::IsNullOrWhiteSpace($jwtSecret)) {
    $bytes = New-Object byte[] 48
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $jwtSecret = [Convert]::ToBase64String($bytes)
}

# Merge optional PostgreSQL connection configured during Inno Setup wizard and delete transient file
$PendingDbFile = Join-Path $LocalDataDir "pending-db-config.json"
if (Test-Path $PendingDbFile) {
    try {
        $pending = Get-Content -Raw $PendingDbFile | ConvertFrom-Json
        if ($pending.connectionString -and -not [string]::IsNullOrWhiteSpace([string]$pending.connectionString)) {
            $dbConnectionString = [string]$pending.connectionString
        }
    } catch {}
    Remove-Item -Force $PendingDbFile -ErrorAction SilentlyContinue
}

$nerpObj = @{
    Security = @{
        JwtSecret = $jwtSecret
    }
}
if (-not [string]::IsNullOrWhiteSpace($dbConnectionString)) {
    $nerpObj.Database = @{
        ConnectionString = $dbConnectionString
    }
}

$secretObj = @{ Nerp = $nerpObj }
$secretObj | ConvertTo-Json -Depth 4 | Set-Content -Path $SecretsFile -Encoding utf8

# Restrict server-secrets.json ACL to current user only
& icacls.exe $SecretsFile /inheritance:r /grant:r "${env:USERNAME}:(R,W)" | Out-Null

# 2. Register per-user Windows Startup shortcut so NerpV3Api auto-starts on sign-in (works without Admin)
$StartupDir = [Environment]::GetFolderPath("Startup")
if (Test-Path $StartupDir) {
    $WshShell = New-Object -ComObject WScript.Shell
    $Shortcut = $WshShell.CreateShortcut((Join-Path $StartupDir "$ServiceName.lnk"))
    $Shortcut.TargetPath = $ApiExePath
    $Shortcut.Arguments = "--urls http://${BindAddress}:${Port}"
    $Shortcut.WorkingDirectory = Split-Path -Parent $ApiExePath
    $Shortcut.WindowStyle = 7
    $Shortcut.Save()
}

# 3. Start local NERP.Api.exe immediately in background bound to loopback if not already listening
$ready = $false
try {
    $r = Invoke-WebRequest -Uri "http://127.0.0.1:$Port/ready" -UseBasicParsing -TimeoutSec 2
    if ($r.StatusCode -eq 200) { $ready = $true }
} catch {}

if (-not $ready -and (Test-Path $ApiExePath)) {
    Start-Process -FilePath $ApiExePath -ArgumentList "--urls", "http://${BindAddress}:${Port}" -WorkingDirectory (Split-Path -Parent $ApiExePath) -WindowStyle Hidden
}
