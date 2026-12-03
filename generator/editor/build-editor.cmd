@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found
  exit /b 1
)
set "REF=-r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Web.Extensions.dll -r:Microsoft.CSharp.dll"
"%CSC%" -nologo -target:library -out:"%~dp0GeneratorLib.dll" %REF% "%~dp0..\runner\Generator.cs"
if errorlevel 1 exit /b 1
"%CSC%" -nologo -target:exe -out:"%~dp0gnrc-editor.exe" %REF% -r:"%~dp0GeneratorLib.dll" ^
  "%~dp0GnrcInputs.cs" "%~dp0EditorServer.cs"
if errorlevel 1 exit /b 1
echo Build OK: %~dp0gnrc-editor.exe
