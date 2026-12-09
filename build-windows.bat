@echo off
setlocal
cd /d "%~dp0"
where node >nul 2>nul
if errorlevel 1 (
  echo Node.js 20 or newer is required. Install it from nodejs.org, then retry.
  pause
  exit /b 1
)
if not exist node_modules (
  echo Installing game dependencies...
  call npm install
  if errorlevel 1 goto failed
)
echo Building The Last Ward Windows installer...
call npm run dist:win
if errorlevel 1 goto failed
echo.
echo Finished. Find The-Last-Ward-Setup-1.0.0.exe in the release folder.
pause
exit /b 0
:failed
echo Build failed. Check the error above.
pause
exit /b 1
