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
"%CSC%" -nologo -target:exe -out:"%~dp0ck201-tests.exe" %REF% -r:"%~dp0GeneratorLib.dll" ^
  "%~dp0TestRunner.cs" ^
  "%~dp0Unit\UnitPositions.cs" ^
  "%~dp0Unit\UnitParams.cs" ^
  "%~dp0Unit\UnitBuiltins.cs" ^
  "%~dp0Unit\UnitNewTemplates.cs" ^
  "%~dp0..\configurator\GnrcInputs.cs" ^
  "%~dp0..\configurator\GnrcCore.cs" ^
  "%~dp0..\configurator\AsusimExport.cs" ^
  "%~dp0..\configurator\ProjectContext.cs" ^
  "%~dp0..\configurator\GlobalContext.cs" ^
  "%~dp0..\configurator\ProjectFiles.cs" ^
  "%~dp0..\configurator\TestsLayout.cs" ^
  "%~dp0..\configurator\AsusimDeviceLayout.cs" ^
  "%~dp0..\configurator\ProbeMap.cs" ^
  "%~dp0..\configurator\UpdateService.cs" ^
  "%~dp0..\configurator\CommandHelp.cs" ^
  "%~dp0Unit\UnitInputs.cs" ^
  "%~dp0Unit\UnitStudio.cs" ^
  "%~dp0Unit\UnitAsusim.cs" ^
  "%~dp0Integration\IntegrationCmain.cs" ^
  "%~dp0E2E\E2ECli.cs"
if errorlevel 1 exit /b 1
echo Tests build OK
