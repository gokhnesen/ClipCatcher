@echo off
setlocal
cd /d "%~dp0.."
if not defined WIXBIN set "WIXBIN=%WIX%bin"
if not exist "%WIXBIN%\candle.exe" (
 echo Set WIXBIN to the directory containing WiX 3.14 candle.exe and light.exe.
 exit /b 1
)
if not exist ClipCatcher.exe call src\build.cmd
if not exist ClipCatcher.exe exit /b 1
"%WIXBIN%\candle.exe" -nologo -arch x64 -out installer\ClipCatcher.wixobj installer\ClipCatcher.wxs || exit /b 1
"%WIXBIN%\light.exe" -nologo -spdb -out ClipCatcher.msi installer\ClipCatcher.wixobj
