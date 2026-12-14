@echo off
REM Build LayarKiri.exe dengan compiler C# bawaan Windows (.NET Framework 4). Hasil: dist\LayarKiri.exe
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist dist mkdir dist
"%CSC%" -nologo -optimize+ -target:winexe -out:dist\LayarKiri.exe -win32icon:icon.ico ^
  -resource:sandymind-logo.png,sandymind-logo.png ^
  -r:System.Web.Extensions.dll -r:Microsoft.CSharp.dll -r:System.Core.dll ^
  LayarKiri.cs || goto :err
powershell -NoProfile -Command "Compress-Archive -Force -Path chrome-extension\* -DestinationPath dist\LayarKiri-Chrome-Extension.zip" || goto :err
echo Selesai: %~dp0dist\LayarKiri.exe + dist\LayarKiri-Chrome-Extension.zip
exit /b 0
:err
echo Build gagal.
exit /b 1
