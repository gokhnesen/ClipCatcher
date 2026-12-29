# ClipCatcher

Press **F12** to save the last **30 or 60 seconds** of your desktop as an MP4. ClipCatcher keeps a rolling history in memory and uses NVIDIA NVENC to encode the screen. There is no recording session to start before a match.

[Turkish guide](docs/guide-tr.md) · [Build from source](#build-from-source) · [Privacy](#privacy)

![ClipCatcher with a full 30-second buffer and the gallery empty, using an example save path](docs/preview.png)

## Quick start

1. Install the requirements below and build the app.
2. Open **ClipCatcher.exe**. The interface is in Turkish. Capture starts immediately, including **system audio and the microphone by default**. Toggle **Sistem sesi** or **Mikrofon** to turn either off.
3. When **Hazır** appears, press **F12** to save the preceding window of video. You can also press it early, after the first second, to save the available history.
4. Find the result in **Kliplerim** or open **Klasörü aç**. New installations use the **ClipCatcher** folder under Windows Videos.
5. Closing the window keeps the app running in the system tray. Right-click the tray icon and choose **Çıkış** to stop capture and exit.

Click the hotkey button to rebind it. Some games and browsers also use F12. If both actions fire, choose a different function key or a combination such as Ctrl+Shift+F9.

## Build from source

Use 64-bit Windows with an NVIDIA GPU that supports H.264 NVENC, a compatible driver and the .NET Framework 4.x compiler. The app has been tested on Windows 11. It has no CPU encoder fallback.

Install an FFmpeg build with **ddagrab** and **h264_nvenc**. A Windows installation option is `winget install --id Gyan.FFmpeg.Essentials -e`. Alternatively, put a trusted `ffmpeg.exe` next to the built executable. The app checks its own directory, Gyan FFmpeg installations under WinGet and then PATH.

From the repository root, run these commands in PowerShell.

```powershell
.\src\build.cmd
.\ClipCatcher.exe
```

The build uses the Windows Framework64 C# compiler. No NuGet restore is needed. FFmpeg and compiled executables are excluded from the repository.

## Capture settings

| Setting | Options |
| --- | --- |
| History | 30 or 60 seconds |
| Frame rate | 30 or 60 FPS at the selected display's resolution |
| Discord | Targets a file smaller than 20,000,000 bytes |
| Small | Targets a file smaller than 10,000,000 bytes |
| High | 12 Mbps video with no file size cap |
| Audio | Default Windows playback device and microphone, mixed into one AAC track |

The screen is encoded continuously into a bounded MPEG-TS ring in memory. Saving starts at a keyframe, so clips may be up to about half a second shorter than requested. ClipCatcher normally copies the H.264 stream into MP4. Size-limited presets retry with a lower bitrate if necessary and report an error if the result is still too large.

Changing duration, frame rate, quality, screen or audio sources resets the history. A disconnected audio device can interrupt capture. Check the device or disable its audio switch if the app keeps retrying. Use borderless windowed mode if an exclusive fullscreen game gives a blank capture.

## Gallery and sharing

- Double-click a clip to play it. Use **Dosyayı göster** to reveal the file in Explorer.
- **İçe aktar** copies an existing MP4 into the current library. Changing the library folder leaves earlier files in place.
- Drag a clip into a Discord conversation, or use **Discord’a aktar** to copy a file reference to the clipboard and bring Discord forward. Choose the conversation, paste and review before sending. ClipCatcher never sends a message for you.

## Privacy

The entire selected display is captured, including notifications. System audio can include calls. Make sure everyone involved agrees to recording. The microphone and system audio controls are independent.

Clips stay local unless you share them. Export uses temporary media files in the Windows temp directory, which a crash can leave behind. Settings, including the selected output path, are stored in `%LOCALAPPDATA%\ClipCatcher\settings.xml`. On first run the app can reuse settings from the earlier Klip application. Exit the old app before opening ClipCatcher to avoid duplicate capture.

## Code map

| File | Responsibility |
| --- | --- |
| [App.cs](src/App.cs) | Settings, tray lifecycle and automatic capture |
| [Replay.cs](src/Replay.cs) | Screen capture, rolling video buffer and MP4 export |
| [Audio.cs](src/Audio.cs) | WASAPI loopback and microphone buffers |
| [Shortcut.cs](src/Shortcut.cs) | F12 handling and shortcut registration |
| [Studio.cs](src/Studio.cs) and [Brand.cs](src/Brand.cs) | Gallery, notifications and interface drawing |
