@echo off
setlocal
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" (
  echo csc.exe not found
  exit /b 1
)

set "REF=C:\Program Files (x86)\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.0"
if not exist "%REF%\PresentationFramework.dll" (
  echo .NET Framework 4.0 reference assemblies not found: "%REF%"
  exit /b 1
)

set "BASE=-r:System.dll -r:System.Core.dll -r:System.Xml.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll -r:System.Web.Extensions.dll -r:Microsoft.CSharp.dll"
set WPF=-r:"%REF%\PresentationFramework.dll" -r:"%REF%\PresentationCore.dll" -r:"%REF%\WindowsBase.dll" -r:"%REF%\System.Xaml.dll"

echo [1/3] GeneratorLib.dll
"%CSC%" -nologo -target:library -out:"%~dp0GeneratorLib.dll" %BASE% "%~dp0..\runner\Generator.cs"
if errorlevel 1 exit /b 1

echo [2/3] ConfiguratorLib.dll
"%CSC%" -nologo -target:library -out:"%~dp0ConfiguratorLib.dll" %BASE% -r:"%~dp0GeneratorLib.dll" ^
  "%~dp0GnrcInputs.cs" "%~dp0GnrcCore.cs" "%~dp0AsusimExport.cs" "%~dp0ProjectContext.cs" "%~dp0GlobalContext.cs" "%~dp0ProjectFiles.cs" "%~dp0TestsLayout.cs" "%~dp0AsusimDeviceLayout.cs" "%~dp0ProbeMap.cs" "%~dp0UpdateService.cs" "%~dp0CommandHelp.cs"
if errorlevel 1 exit /b 1

echo [3/3] GlobalModelConfigurator.exe
"%CSC%" -nologo -target:winexe -out:"%~dp0GlobalModelConfigurator.exe" %BASE% %WPF% ^
  -r:"%~dp0GeneratorLib.dll" -r:"%~dp0ConfiguratorLib.dll" ^
  "%~dp0DiagramView.cs" "%~dp0WindowSizing.cs" "%~dp0AddBlockWindow.cs" "%~dp0ProjectListWindow.cs" "%~dp0RenameWindow.cs" "%~dp0InputStateWindow.cs" "%~dp0HelpWindow.cs" "%~dp0SheetWindow.cs" "%~dp0ValidationWindow.cs" "%~dp0ConnectionSchemeWindow.cs" "%~dp0TestsTableView.cs" "%~dp0AsusimConnectionsView.cs" "%~dp0BlockCodeWindow.cs" "%~dp0UpdateWindow.cs" "%~dp0LiveWindow.cs" "%~dp0MainWindow.cs" "%~dp0ConfiguratorApp.cs"
if errorlevel 1 exit /b 1

echo Build OK: %~dp0GlobalModelConfigurator.exe
