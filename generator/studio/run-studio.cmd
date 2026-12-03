@echo off
setlocal
if not exist "%~dp0gnrc-studio.exe" (
  call "%~dp0build-studio.cmd" || exit /b 1
)
start "" "%~dp0gnrc-studio.exe" %*
