@echo off
setlocal EnableExtensions
title NERP Enterprise V3 - 1-Click Launcher
cd /d "%~dp0"

echo ============================================================
echo   NERP ENTERPRISE V3 - 1-CLICK LAUNCHER (WINDOWS)
echo ============================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ERROR] .NET 8 SDK belum terpasang di laptop ini.
    echo         Jalankan perintah berikut di PowerShell lalu coba lagi:
    echo         winget install --id Microsoft.DotNet.SDK.8 -e
    echo.
    pause
    exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference = 'Stop';" ^
  "$repoRoot = (Get-Location).Path;" ^
  "$cfgDir = Join-Path $env:LOCALAPPDATA 'NERP.Enterprise.V3';" ^
  "New-Item -ItemType Directory -Force -Path $cfgDir | Out-Null;" ^
  "" ^
  "# 1. Persistent random JWT secret per laptop (zero hardcoded secrets)" ^
  "$jwtFile = Join-Path $cfgDir 'local-dev-jwt.txt';" ^
  "if (-not (Test-Path $jwtFile)) {" ^
  "  $bytes = New-Object byte[] 48;" ^
  "  [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes);" ^
  "  [System.Convert]::ToBase64String($bytes) | Set-Content -NoNewline -Path $jwtFile;" ^
  "}" ^
  "$jwtSecret = (Get-Content -Raw $jwtFile).Trim();" ^
  "" ^
  "# 2. Auto-detect PostgreSQL 16 & zero-SQL auto-bootstrap (cached after first setup)" ^
  "$dbCfgFile = Join-Path $cfgDir 'local-dev-db.txt';" ^
  "$dbConn = '';" ^
  "if (Test-Path $dbCfgFile) {" ^
  "  $dbConn = (Get-Content -Raw $dbCfgFile).Trim();" ^
  "  Write-Host '[DB] Menggunakan konfigurasi PostgreSQL lokal tersimpan.' -ForegroundColor Green;" ^
  "} else {" ^
  "  $pgBin = @('C:\Program Files\PostgreSQL\16\bin','C:\Program Files\PostgreSQL\17\bin','C:\Program Files\PostgreSQL\15\bin') | Where-Object { Test-Path (Join-Path $_ 'psql.exe') } | Select-Object -First 1;" ^
  "  if ($pgBin) {" ^
  "    Write-Host '[DB] PostgreSQL lokal terdeteksi di:' $pgBin -ForegroundColor Cyan;" ^
  "    $pgPass = Read-Host 'Masukkan password user postgres (atau tekan ENTER untuk mode cepat tanpa DB dulu)';" ^
  "    if (-not [string]::IsNullOrWhiteSpace($pgPass)) {" ^
  "      $env:PGPASSWORD = $pgPass;" ^
  "      $psql = Join-Path $pgBin 'psql.exe';" ^
  "      Write-Host '[DB] Membuat database nerp_v3 jika belum ada...' -ForegroundColor Yellow;" ^
  "      $exists = & $psql -U postgres -tAc \"SELECT 1 FROM pg_database WHERE datname='nerp_v3'\" 2>$null;" ^
  "      if ($exists.Trim() -ne '1') { & $psql -U postgres -v ON_ERROR_STOP=1 -c 'CREATE DATABASE nerp_v3;' | Out-Null; }" ^
  "      Write-Host '[DB] Menerapkan 13 migrasi & 12 schema portabel NERP...' -ForegroundColor Yellow;" ^
  "      $sqlPath = Join-Path $repoRoot 'deploy\nerp-v3-portable-bootstrap.sql';" ^
  "      & $psql -U postgres -d nerp_v3 -v ON_ERROR_STOP=1 -f $sqlPath | Out-Null;" ^
  "      $appBytes = New-Object byte[] 24;" ^
  "      [System.Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($appBytes);" ^
  "      $appPass = [System.Convert]::ToBase64String($appBytes).Replace('+','A').Replace('/','B').Replace('=','C');" ^
  "      $roleSql = \"DO `$`$ BEGIN IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'nerp_app') THEN CREATE ROLE nerp_app LOGIN PASSWORD '$appPass' NOSUPERUSER NOBYPASSRLS; ELSE ALTER ROLE nerp_app WITH LOGIN PASSWORD '$appPass' NOSUPERUSER NOBYPASSRLS; END IF; END `$`$; GRANT USAGE ON SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app; GRANT SELECT, INSERT, UPDATE, DELETE ON ALL TABLES IN SCHEMA platform, iam, masterdata, inventory, procurement, sales, finance, wms, distribution, sfa, compliance_promo, integrations_bi TO nerp_app;\";" ^
  "      & $psql -U postgres -d nerp_v3 -v ON_ERROR_STOP=1 -c $roleSql | Out-Null;" ^
  "      $env:PGPASSWORD = '';" ^
  "      $dbConn = \"Host=localhost;Port=5432;Database=nerp_v3;Username=nerp_app;Password=$appPass\";" ^
  "      $dbConn | Set-Content -NoNewline -Path $dbCfgFile;" ^
  "      Write-Host '[DB] PostgreSQL 16 NERP siap! (Selanjutnya tidak perlu isi password lagi).' -ForegroundColor Green;" ^
  "    } else {" ^
  "      Write-Host '[DB] Berjalan dalam mode cepat InMemory (tanpa PostgreSQL).' -ForegroundColor Yellow;" ^
  "    }" ^
  "  } else {" ^
  "    Write-Host '[DB] PostgreSQL belum terdeteksi — berjalan dalam mode cepat InMemory.' -ForegroundColor Yellow;" ^
  "  }" ^
  "}" ^
  "" ^
  "# 3. Start NERP.Api in background if port 8080 is not yet responding" ^
  "$apiReady = $false;" ^
  "try { $r = Invoke-WebRequest -Uri 'http://localhost:8080/ready' -UseBasicParsing -TimeoutSec 2; if ($r.StatusCode -eq 200) { $apiReady = $true } } catch {}" ^
  "if (-not $apiReady) {" ^
  "  Write-Host '[API] Menyalakan server lokal NERP.Api di http://localhost:8080 ...' -ForegroundColor Cyan;" ^
  "  $apiCmd = \"`$env:Nerp__Security__JwtSecret='$jwtSecret'; `$env:ASPNETCORE_URLS='http://localhost:8080';\";" ^
  "  if (-not [string]::IsNullOrWhiteSpace($dbConn)) { $apiCmd += \" `$env:NERP_DB_CONNECTION_STRING='$dbConn';\"; }" ^
  "  $apiCmd += \" Set-Location '$repoRoot'; dotnet run --project src\NERP.Api\NERP.Api.csproj -c Release\";" ^
  "  Start-Process powershell -WindowStyle Minimized -ArgumentList '-NoProfile','-ExecutionPolicy','Bypass','-Command',$apiCmd | Out-Null;" ^
  "  for ($i = 0; $i -lt 45; $i++) {" ^
  "    Start-Sleep -Seconds 1;" ^
  "    try { $r = Invoke-WebRequest -Uri 'http://localhost:8080/ready' -UseBasicParsing -TimeoutSec 2; if ($r.StatusCode -eq 200) { $apiReady = $true; break } } catch {}" ^
  "  }" ^
  "}" ^
  "if (-not $apiReady) { throw 'Server NERP.Api belum merespons di http://localhost:8080/ready. Cek jendela PowerShell minimized untuk detail error.' }" ^
  "Write-Host '[API] Server NERP.Api SIAP di http://localhost:8080!' -ForegroundColor Green;" ^
  "Write-Host '[UI] Membuka aplikasi Desktop NERP Enterprise V3...' -ForegroundColor Cyan;" ^
  "& dotnet run --project src\NERP.Desktop.Wpf\NERP.Desktop.Wpf.csproj -c Release"

if errorlevel 1 (
    echo.
    echo [ERROR] Terjadi kendala saat menjalankan NERP. Lihat pesan di atas.
    pause
    exit /b 1
)
