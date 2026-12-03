@echo off
setlocal
set "PORT=8765"
set "URL=http://127.0.0.1:%PORT%/"

rem Если редактор уже запущен, не пересобираем exe (он занят) — просто открываем браузер.
powershell -NoProfile -Command "try { $c = New-Object Net.WebClient; $c.DownloadString('%URL%api/status') | Out-Null; exit 0 } catch { exit 1 }"
if not errorlevel 1 (
  echo Editor is already running: %URL%
  start "" "%URL%"
  exit /b 0
)

call "%~dp0build-editor.cmd" || exit /b 1
if not exist "%~dp0..\graph\gnrc-graph.exe" (
  call "%~dp0..\graph\build-graph.cmd" || exit /b 1
)
start "" "%URL%"
"%~dp0gnrc-editor.exe" --port %PORT%
