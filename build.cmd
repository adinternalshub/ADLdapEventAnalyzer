@echo off
rem ADLdapEventAnalyzer - build.cmd
rem Builds ADLdapEventAnalyzer.exe with the C# compiler that ships with .NET Framework 4.x.
rem No Visual Studio, SDK or third-party tools needed. No admin rights needed.
setlocal
cd /d "%~dp0"

set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
if not exist "%CSC%" (
  echo ERROR: csc.exe from .NET Framework 4.x was not found.
  exit /b 1
)
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
if not exist "%FW%\System.IO.Compression.dll" set FW=%WINDIR%\Microsoft.NET\Framework\v4.0.30319

if not exist bin mkdir bin
set REFS=/r:System.dll /r:System.Core.dll /r:System.Data.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.DirectoryServices.dll /r:System.Xml.dll /r:"%FW%\System.IO.Compression.dll"
set SRC=src\*.cs Properties\AssemblyInfo.cs
set COMMON=/nologo /target:winexe /optimize+ /platform:anycpu /utf8output /win32manifest:app.manifest %REFS%

if not exist res\app.ico (
  echo [1/2] Drawing the application icon...
  "%CSC%" %COMMON% /out:bin\_icon.exe %SRC% || exit /b 1
  bin\_icon.exe /makeicon:res\app.ico
  del bin\_icon.exe
)

echo [2/2] Compiling ADLdapEventAnalyzer.exe...
"%CSC%" %COMMON% /win32icon:res\app.ico /out:bin\ADLdapEventAnalyzer.exe %SRC% || exit /b 1
if exist ADLdapEventAnalyzer.exe.config copy /y ADLdapEventAnalyzer.exe.config bin\ >nul
echo.
echo Built: %CD%\bin\ADLdapEventAnalyzer.exe
endlocal
