@echo off
cd /d "%~dp0"
if exist "MouseMover.exe" goto launch
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1"
if errorlevel 1 (
    pause
    exit /b 1
)
:launch
start "" "%~dp0MouseMover.exe"
