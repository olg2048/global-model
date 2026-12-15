@echo off
setlocal
if not exist "%~dp0GlobalModelConfigurator.exe" (
  call "%~dp0build-configurator.cmd" || exit /b 1
)
start "" "%~dp0GlobalModelConfigurator.exe" %*
