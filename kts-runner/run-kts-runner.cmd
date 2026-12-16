@echo off
setlocal
if not exist "%~dp0KtsRunner.exe" (
  call "%~dp0build-kts-runner.cmd" || exit /b 1
)
start "" "%~dp0KtsRunner.exe" %*
