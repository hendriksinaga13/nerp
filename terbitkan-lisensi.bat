@echo off
setlocal
cd /d "%~dp0"

REM Klik 2x file ini untuk membuka NERP Vendor License Studio (otomatis inisialisasi kunci developer!)
if "%~1"=="" (
    call gradlew.bat :nerp-license:run --quiet --console=plain
) else (
    call gradlew.bat :nerp-license:run --quiet --console=plain --args="%*"
)
endlocal
