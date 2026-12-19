@echo off
rem Installs RadialBar for the person signed in: copies it to a permanent folder,
rem adds a Start menu shortcut, sets it to start with Windows, and starts it.
rem Run it again after a rebuild to update; your menu.json and settings.json are kept.
setlocal
set "DEST=%LOCALAPPDATA%\Programs\RadialBar"
if not exist "%~dp0RadialBar.exe" (
  echo RadialBar.exe is not next to this file. Run build.cmd first, or download it from the Releases page.
  exit /b 1
)
rem Stop a running copy, then give Windows a moment to let go of the file.
taskkill /im RadialBar.exe /f >nul 2>&1 && ping -n 2 127.0.0.1 >nul
if not exist "%DEST%" mkdir "%DEST%"
copy /y "%~dp0RadialBar.exe" "%DEST%\" >nul
if errorlevel 1 (
  echo Could not copy RadialBar.exe to %DEST%.
  exit /b 1
)
if exist "%~dp0menu.json" if not exist "%DEST%\menu.json" copy "%~dp0menu.json" "%DEST%\" >nul
if exist "%~dp0download-video.cmd" copy /y "%~dp0download-video.cmd" "%DEST%\" >nul
if exist "%~dp0settings.json" if not exist "%DEST%\settings.json" copy "%~dp0settings.json" "%DEST%\" >nul
powershell -NoProfile -Command "$d = Join-Path $env:LOCALAPPDATA 'Programs\RadialBar'; $s = (New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path ([Environment]::GetFolderPath('Programs')) 'RadialBar.lnk')); $s.TargetPath = Join-Path $d 'RadialBar.exe'; $s.WorkingDirectory = $d; $s.Description = 'RadialBar'; $s.Save()"
reg add "HKCU\Software\Microsoft\Windows\CurrentVersion\Run" /v RadialBar /t REG_SZ /d "\"%DEST%\RadialBar.exe\"" /f >nul
start "" "%DEST%\RadialBar.exe"
echo RadialBar is installed in %DEST%
echo It is in the Start menu and starts with Windows.
