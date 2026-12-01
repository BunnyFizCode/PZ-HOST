@echo off
setlocal
chcp 65001 >nul
cd /d "%~dp0"
set "CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if not exist "%CSC%" set "CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe"
if not exist "%CSC%" goto nocsc
if not exist dist mkdir dist
echo Building PZ-Host Sledgehammer / Derleniyor...
"%CSC%" /nologo /codepage:65001 /target:winexe /platform:anycpu /optimize+ /win32icon:assets\app.ico /out:"dist\PZ-Host Sledgehammer.exe" /resource:assets\Ana_Ekran_Logosu.png,PZHost.Logo.png /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:System.Security.dll src\*.cs
if errorlevel 1 goto fail
echo.
echo Done / Tamam: dist\PZ-Host Sledgehammer.exe
if not defined CI pause
exit /b 0
:nocsc
echo ERROR: .NET Framework compiler (csc.exe) not found. / HATA: csc.exe bulunamadi.
if not defined CI pause
exit /b 1
:fail
echo.
echo BUILD FAILED / DERLEME HATASI. Copy the error text above and report it.
if not defined CI pause
exit /b 1
