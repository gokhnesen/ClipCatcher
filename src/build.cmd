@echo off
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /r:Microsoft.VisualBasic.dll /r:System.IO.Compression.dll /optimize+ /platform:x64 /target:winexe /win32icon:ClipCatcher.ico /out:..\ClipCatcher.exe App.cs Theme.cs Editor.cs TrimTimeline.cs Library.cs Uninstall.cs Brand.cs Studio.cs Shortcut.cs Replay.cs Audio.cs History.cs Setup.cs VideoEncoder.cs
