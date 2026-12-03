@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
set "VBC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\vbc.exe"
if not exist "%VBC%" set "VBC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\vbc.exe"
if not exist "%CSC%" (
  echo csc.exe not found
  exit /b 1
)
if not exist "%VBC%" (
  echo vbc.exe not found
  exit /b 1
)
"%CSC%" -nologo -target:library -out:"%~dp0GeneratorLib.dll" -r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll "%~dp0..\runner\Generator.cs"
if errorlevel 1 exit /b 1
set "REF=-r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:Microsoft.VisualBasic.dll"
"%VBC%" -nologo -target:exe -out:"%~dp0ck201-tests.exe" %REF% -r:"%~dp0GeneratorLib.dll" ^
  "%~dp0TestRunner.vb" ^
  "%~dp0Unit\UnitPositions.vb" ^
  "%~dp0Unit\UnitParams.vb" ^
  "%~dp0Unit\UnitBuiltins.vb" ^
  "%~dp0Integration\IntegrationCmain.vb" ^
  "%~dp0E2E\E2ECli.vb"
if errorlevel 1 exit /b 1
echo Tests build OK
