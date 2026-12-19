@echo off
rem Downloads the video whose link is on the clipboard, with yt-dlp: YouTube, Instagram, Facebook, TikTok,
rem X (Twitter), Reddit, Vimeo, Twitch clips and many more. Copy a link, then pick this from RadialBar.
rem Videos are saved to Videos\RadialBar. Only download what you have the right to.
setlocal
title RadialBar: download video
where yt-dlp >nul 2>&1
if errorlevel 1 (
  echo This needs yt-dlp, which is not installed. To install it, run:
  echo.
  echo     winget install yt-dlp.yt-dlp
  echo.
  pause
  exit /b 1
)
set "URL="
for /f "usebackq delims=" %%U in (`powershell -NoProfile -Command "$c = Get-Clipboard -Raw; if ($c) { $c = $c.Trim(); if ($c -match '^https?://\S+$') { $c } }"`) do set "URL=%%U"
if not defined URL (
  echo There is no link on the clipboard. Copy a video link first, then pick this again.
  timeout /t 6 >nul
  exit /b 1
)
set "OUT=%USERPROFILE%\Videos\RadialBar"
if not exist "%OUT%" mkdir "%OUT%"
echo Downloading "%URL%"
echo to %OUT%
echo.
yt-dlp --no-playlist -f "bv*[ext=mp4]+ba[ext=m4a]/b[ext=mp4]/bv*+ba/b" --merge-output-format mp4 -o "%OUT%\%%(title).80s [%%(id)s].%%(ext)s" "%URL%"
if errorlevel 1 (
  echo.
  echo The download did not work. The site may not be supported, or the video may be private.
  pause
  exit /b 1
)
explorer "%OUT%"
