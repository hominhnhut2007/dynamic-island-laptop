@echo off
setlocal
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
cd /d "%~dp0"
"%FW%\csc.exe" /nologo /codepage:65001 /optimize /target:winexe /out:DynamicIsland.exe ^
  /r:"%FW%\WPF\PresentationFramework.dll" /r:"%FW%\WPF\PresentationCore.dll" /r:"%FW%\WPF\WindowsBase.dll" ^
  /r:"%FW%\System.Xaml.dll" /r:System.Windows.Forms.dll /r:System.Drawing.dll ^
  DynamicIsland.cs
if errorlevel 1 (echo Build that bai & exit /b 1)
echo Build xong: DynamicIsland.exe
