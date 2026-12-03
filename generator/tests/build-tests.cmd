@echo off
setlocal
set "VBC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\vbc.exe"
if not exist "%VBC%" set "VBC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\vbc.exe"
if not exist "%VBC%" (
  echo vbc.exe not found
  exit /b 1
)
set "REF=-r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:Microsoft.VisualBasic.dll"
"%VBC%" -nologo -target:library -out:"%~dp0GeneratorLib.dll" %REF% "%~dp0..\runner\Generator.vb"
if errorlevel 1 exit /b 1
"%VBC%" -nologo -target:exe -out:"%~dp0ck201-tests.exe" %REF% -r:"%~dp0GeneratorLib.dll" "%~dp0Tests.vb"
if errorlevel 1 exit /b 1
echo Tests build OK
