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

set BASE=-r:System.dll -r:System.Core.dll
set WPF=-r:"%REF%\PresentationFramework.dll" -r:"%REF%\PresentationCore.dll" -r:"%REF%\WindowsBase.dll" -r:"%REF%\System.Xaml.dll"

echo [1/1] KtsRunner.exe
"%CSC%" -nologo -target:winexe -out:"%~dp0KtsRunner.exe" %BASE% %WPF% ^
  "%~dp0KtsDocument.cs" "%~dp0KtsModelCompiler.cs" "%~dp0KtsDevices.cs" "%~dp0KtsRunEngine.cs" "%~dp0KtsVerify.cs" "%~dp0MainWindow.cs" "%~dp0KtsRunnerApp.cs"
if errorlevel 1 exit /b 1

echo Build OK: %~dp0KtsRunner.exe
