@echo off
setlocal
call "%~dp0build-editor.cmd" || exit /b 1
if not exist "%~dp0..\graph\gnrc-graph.exe" (
  call "%~dp0..\graph\build-graph.cmd" || exit /b 1
)
start "" "http://127.0.0.1:8765/"
"%~dp0gnrc-editor.exe" --port 8765
