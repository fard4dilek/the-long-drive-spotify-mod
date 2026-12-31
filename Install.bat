@echo off
setlocal
cd /d "%~dp0"
echo.
echo Spotify Radio Mod - One-Click Installer
echo =======================================
echo.
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1"
set EXIT_CODE=%ERRORLEVEL%
echo.
if not "%EXIT_CODE%"=="0" (
  echo Installer finished with errors.
) else (
  echo Done.
)
pause
exit /b %EXIT_CODE%
