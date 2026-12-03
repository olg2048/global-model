@echo off
setlocal
cd /d "%~dp0..\.."
"%~dp0ck201-gen.exe"
if errorlevel 1 exit /b 1
