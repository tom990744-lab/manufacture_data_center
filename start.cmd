@echo off
chcp 65001 >nul
title DataHub - One-click Start
setlocal
set "PS_EXE=pwsh"
where pwsh >nul 2>nul || set "PS_EXE=powershell"
"%PS_EXE%" -NoProfile -ExecutionPolicy Bypass -File "%~dp0start.ps1" %*
if errorlevel 1 (
    echo.
    pause
) else (
    timeout /t 5 /nobreak >nul 2>nul
)
endlocal
