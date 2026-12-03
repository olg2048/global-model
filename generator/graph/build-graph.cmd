@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found
  exit /b 1
)
set "REF=-r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Web.Extensions.dll"
"%CSC%" -nologo -target:library -out:"%~dp0GeneratorLib.dll" %REF% "%~dp0..\runner\Generator.cs"
if errorlevel 1 exit /b 1
"%CSC%" -nologo -target:exe -out:"%~dp0gnrc-graph.exe" %REF% -r:"%~dp0GeneratorLib.dll" "%~dp0GraphExport.cs"
if errorlevel 1 exit /b 1
cd /d "%~dp0..\.."
"%~dp0gnrc-graph.exe" --gnrc "generator\data\GNRC.xlsx" --ports "generator\data\ports.json" --out "generator\viewer\graph.js" --json "generator\viewer\graph.json"
if errorlevel 1 exit /b 1
echo Graph OK: generator\viewer\graph.js
