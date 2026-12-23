<#
.SYNOPSIS
    Zero-Code Windows Service & Local Secret Bootstrapper executed automatically by Inno Setup
    when the customer selects "Server + Client (All-in-One Kantor)".
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ApiExePath,
    [int]$Port = 8080
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$ProgramDataDir = Join-Path $env:ProgramData "NERP.Enterprise.V3"
New-Item -ItemType Directory -Force -Path $ProgramDataDir | Out-Null

# 1. Generate machine-unique 48-byte random JWT secret if not already present (zero hardcoded secrets)
$SecretsFile = Join-Path $ProgramDataDir "server-secrets.json"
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

# 2. Register and start Windows Service (NerpV3Api) listening on LAN port 8080
$ServiceName = "NerpV3Api"
$binArg = "`"$ApiExePath`" --urls http://0.0.0.0:$Port"

if (Get-Service -Name $ServiceName -ErrorAction SilentlyContinue) {
    Stop-Service -Name $ServiceName -Force -ErrorAction SilentlyContinue
    sc.exe config $ServiceName binPath= $binArg start= auto | Out-Null
} else {
    sc.exe create $ServiceName binPath= $binArg start= auto DisplayName= "NERP Enterprise V3 API Server" | Out-Null
}
Start-Service -Name $ServiceName -ErrorAction SilentlyContinue

# 3. Open Windows Firewall for LAN Client PCs
New-NetFirewallRule -DisplayName "NERP Enterprise V3 API (Port $Port)" `
    -Direction Inbound -Protocol TCP -LocalPort $Port -Action Allow -ErrorAction SilentlyContinue | Out-Null
