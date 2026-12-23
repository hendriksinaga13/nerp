<#
.SYNOPSIS
    Zero-Code Local API Server & Secret Bootstrapper executed automatically by Inno Setup
    when the customer selects "Server + Client (All-in-One Kantor)".
    Works with OR without Administrator privileges (no Windows Service Error 1053).
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ApiExePath,
    [int]$Port = 8080
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "SilentlyContinue"

$ServiceName = "NerpV3Api"
$LocalDataDir = Join-Path $env:LOCALAPPDATA "NERP.Enterprise.V3"
New-Item -ItemType Directory -Force -Path $LocalDataDir | Out-Null

# 1. Generate machine-unique 48-byte random JWT secret if not already present (zero hardcoded secrets)
$SecretsFile = Join-Path $LocalDataDir "server-secrets.json"
if (-not (Test-Path $SecretsFile)) {
    $bytes = New-Object byte[] 48
    [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $jwtSecret = [Convert]::ToBase64String($bytes)

    $secretObj = @{
        Nerp = @{
            Security = @{
                JwtSecret = $jwtSecret
            }
        }
    }
    $secretObj | ConvertTo-Json -Depth 4 | Set-Content -Path $SecretsFile -Encoding utf8
}

# 2. Register per-user Windows Startup shortcut so NerpV3Api auto-starts on sign-in (works without Admin)
$StartupDir = [Environment]::GetFolderPath("Startup")
if (Test-Path $StartupDir) {
    $WshShell = New-Object -ComObject WScript.Shell
    $Shortcut = $WshShell.CreateShortcut((Join-Path $StartupDir "$ServiceName.lnk"))
    $Shortcut.TargetPath = $ApiExePath
    $Shortcut.Arguments = "--urls http://0.0.0.0:$Port"
    $Shortcut.WorkingDirectory = Split-Path -Parent $ApiExePath
    $Shortcut.WindowStyle = 7
    $Shortcut.Save()
}

# 3. Start local NERP.Api.exe immediately in background if not already listening
$ready = $false
try {
    $r = Invoke-WebRequest -Uri "http://localhost:$Port/ready" -UseBasicParsing -TimeoutSec 2
    if ($r.StatusCode -eq 200) { $ready = $true }
} catch {}

if (-not $ready -and (Test-Path $ApiExePath)) {
    Start-Process -FilePath $ApiExePath -ArgumentList "--urls", "http://0.0.0.0:$Port" -WorkingDirectory (Split-Path -Parent $ApiExePath) -WindowStyle Hidden
}

# 4. Best-effort LAN Firewall rule (succeeds if installed with Admin rights)
New-NetFirewallRule -DisplayName "NERP Enterprise V3 API (Port $Port)" `
    -Direction Inbound -Protocol TCP -LocalPort $Port -Action Allow -ErrorAction SilentlyContinue | Out-Null
