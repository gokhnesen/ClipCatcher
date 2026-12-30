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
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /optimize+ /platform:x64 /target:winexe /win32icon:src\ClipCatcher.ico /out:ClipCatcher-Uninstall.exe installer\Uninstall.cs || exit /b 1
"%WIXBIN%\candle.exe" -nologo -arch x64 -out installer\ installer\ClipCatcher.wxs installer\SetupUI.wxs || exit /b 1
"%WIXBIN%\light.exe" -nologo -spdb -ext WixUIExtension -out ClipCatcher.msi installer\ClipCatcher.wixobj installer\SetupUI.wixobj
