@echo off
setlocal
cd /d "%~dp0"
echo.
echo Spotify Radio Mod - One-Click Installer
echo Made by fard4dilek
echo =======================================
echo.

if not exist "%~dp0Install.ps1" (
  echo [X] Install.ps1 was not found next to Install.bat.
  echo.
  echo This usually happens when you run Install.bat from inside a ZIP/RAR preview.
  echo Please extract the FULL ZIP/folder first, then run Install.bat again.
  echo.
  echo Needed files in the same folder:
  echo   - Install.bat
  echo   - Install.ps1
  echo   - SpotifyRadioMod.dll
  echo   - installer\  ^(optional, for MelonLoader^)
  echo.
  pause
  exit /b 1
)

powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1"
set EXIT_CODE=%ERRORLEVEL%
echo.
if not "%EXIT_CODE%"=="0" (
  echo Installer finished with errors.
) else (
  echo Done. - Made by fard4dilek
)
pause
exit /b %EXIT_CODE%
