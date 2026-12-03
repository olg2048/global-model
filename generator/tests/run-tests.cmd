@echo off
setlocal
call "%~dp0..\runner\build.cmd" || exit /b 1
call "%~dp0build-tests.cmd" || exit /b 1
"%~dp0ck201-tests.exe" %*
set "RC=%errorlevel%"
exit /b %RC%
