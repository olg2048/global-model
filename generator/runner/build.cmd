@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found
  exit /b 1
)
"%CSC%" -nologo -target:exe -out:"%~dp0model-gen.exe" -r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll "%~dp0Generator.cs"
if errorlevel 1 exit /b 1
echo Build OK: %~dp0model-gen.exe
