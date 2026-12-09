@echo off
rem Build deck.md into dist\deck.html
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
