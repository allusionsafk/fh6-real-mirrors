@echo off
title Uninstall Real Mirrors
if not exist "%~dp0RealMirrors.ps1" (
  echo Please unzip the whole download first, then double-click Uninstall in the unzipped folder.
  echo.
  pause
  exit /b 1
)
set "RM_SCRIPT=%~dp0RealMirrors.ps1"
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -ExecutionPolicy Bypass -Command "try { & $env:RM_SCRIPT Undo -Friendly } catch { Write-Host; Write-Host $_.Exception.Message -ForegroundColor Yellow; exit 1 }"
set RM_CODE=%ERRORLEVEL%
echo.
pause
exit /b %RM_CODE%
