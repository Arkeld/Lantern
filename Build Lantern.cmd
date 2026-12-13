@echo off
setlocal
cd /d "%~dp0"
set "FX=%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319"
set "CS=%FX%\csc.exe"
if not exist "%CS%" goto missing
set "W=%FX%\WPF"
if not exist "%W%\PresentationFramework.dll" goto missing
set "XAML=%FX%\System.Xaml.dll"
if not exist "%XAML%" set "XAML=%W%\System.Xaml.dll"
if not exist "%XAML%" for /d %%G in ("%SystemRoot%\Microsoft.NET\assembly\GAC_MSIL\System.Xaml\v4.0_*") do if exist "%%G\System.Xaml.dll" set "XAML=%%G\System.Xaml.dll"
if not exist "%XAML%" goto missing
echo Building Lantern for Windows x64...
"%CS%" /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /win32icon:Lantern.ico /win32manifest:app.manifest /out:Lantern.exe /r:"%W%\PresentationCore.dll" /r:"%W%\PresentationFramework.dll" /r:"%W%\WindowsBase.dll" /r:"%XAML%" /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll App.cs Index.cs Metadata.cs Preview.cs Checks.cs > Build-log.txt 2>&1
set "RUNSTATUS=%ERRORLEVEL%"
type Build-log.txt
if not "%RUNSTATUS%"=="0" goto failed
if errorlevel 1 goto failed
echo Checking database and metadata support...
start "" /wait "%CD%\Lantern.exe" --test
if errorlevel 1 goto failed
echo Tests passed. You can now open Lantern.exe directly.
if /i "%~1"=="--ci" exit /b 0
start "" "%CD%\Lantern.exe"
exit /b 0
:missing
echo Windows x64 .NET Framework 4.x with WPF could not be found.
:failed
echo Build or checks failed. Check messages above and Test-results.txt if present.
if /i "%~1"=="--ci" exit /b 1
pause
exit /b 1
