@echo off
setlocal EnableExtensions
title NERP Enterprise V3 - 1-Click Build Installer EXE
cd /d "%~dp0"

echo ============================================================
echo   NERP ENTERPRISE V3 - 1-CLICK BUILD INSTALLER (.EXE)
echo ============================================================
echo.

where dotnet >nul 2>&1
if errorlevel 1 (
    echo [ERROR] .NET 8 SDK belum terpasang.
    echo         Instal dulu dengan: winget install --id Microsoft.DotNet.SDK.8 -e
    pause
    exit /b 1
)

set "ISCC_FOUND="
where ISCC.exe >nul 2>&1 && set "ISCC_FOUND=1"
if not defined ISCC_FOUND if exist "%ProgramFiles(x86)%\Inno Setup 6\ISCC.exe" set "ISCC_FOUND=1"
if not defined ISCC_FOUND if exist "%ProgramFiles%\Inno Setup 6\ISCC.exe" set "ISCC_FOUND=1"
if not defined ISCC_FOUND (
    echo [ERROR] Inno Setup 6 ^(ISCC.exe^) belum terpasang.
    echo         Instal dulu dengan: winget install --id JRSoftware.InnoSetup -e
    pause
    exit /b 1
)

set "NERP_VERSION=3.1.1"
if not "%~1"=="" set "NERP_VERSION=%~1"
set "NERP_URL=http://localhost:8080"

echo Masukkan URL Server default untuk installer pelanggan:
echo   - Tekan ENTER saja untuk mode Offline / LAN ^(http://localhost:8080^)
echo   - Atau ketik URL Cloud Anda ^(contoh: https://api.nerp-anda.com^)
echo.
set /p "INPUT_URL=Default Server URL [http://localhost:8080]: "
if not "%INPUT_URL%"=="" set "NERP_URL=%INPUT_URL%"

echo.
echo [BUILD] Memulai build installer self-contained win-x64...
echo         Versi : %NERP_VERSION%
echo         URL   : %NERP_URL%
echo.

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0scripts\build-windows-installer.ps1" -Version "%NERP_VERSION%" -DefaultServerUrl "%NERP_URL%"
if errorlevel 1 (
    echo.
    echo [ERROR] Build installer gagal. Periksa log error di atas.
    pause
    exit /b 1
)

echo.
echo ============================================================
echo   [SUKSES] File .EXE installer siap di folder artifacts\installer\
echo ============================================================
explorer "%~dp0artifacts\installer"
pause
