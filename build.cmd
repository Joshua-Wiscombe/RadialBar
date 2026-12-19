@echo off
rem Rebuilds RadialBar.exe with the C# compiler that ships with Windows. Nothing else needs installing.
cd /d "%~dp0"
set ICON=
if exist RadialBar.ico set ICON=/win32icon:RadialBar.ico
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /unsafe /platform:anycpu /out:RadialBar.exe %ICON% /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Runtime.dll /r:"%WINDIR%\System32\WinMetadata\Windows.Media.winmd" /r:"%WINDIR%\System32\WinMetadata\Windows.Foundation.winmd" RadialBar.cs Settings.cs Finder.cs Editor.cs Downloader.cs
