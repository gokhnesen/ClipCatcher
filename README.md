# ClipCatcher

**[Windows installer (MSI)](https://github.com/gokhnesen/ClipCatcher/releases/latest/download/ClipCatcher.msi)** · **[Portable EXE](https://github.com/gokhnesen/ClipCatcher/releases/latest/download/ClipCatcher.exe)** · [Release notes and checksum](https://github.com/gokhnesen/ClipCatcher/releases/latest)

Windows 11 x64 · NVIDIA / AMD / Intel / CPU · No terminal or build tools required

Press **F12** to save the last **30 or 60 seconds** of your desktop as an MP4. ClipCatcher keeps a rolling history in memory and automatically selects an H.264 encoder. There is no recording session to start before a match.

[Turkish guide](docs/guide-tr.md) · [Build from source](#build-from-source) · [Privacy](#privacy)

![ClipCatcher capture settings and recent clips](docs/preview.png)

## Quick start

1. Exit any running copy using **Çıkış** in the tray. Choose the MSI for a per-user installation with a Start menu shortcut. Click **Change…** on the destination folder page to choose where the app is installed. The portable EXE runs directly from the folder you put it in.
2. Open **ClipCatcher.exe**. If FFmpeg is missing, select **Download and open** (**İndir ve aç**) to fetch it once. The main interface is in Turkish. As soon as FFmpeg is available, capture starts automatically, including **system audio and the microphone by default**. Toggle **Sistem sesi** or **Mikrofon** to turn either off.
3. When **Hazır** appears, press **F12** to save the preceding window of video. You can also press it early, after the first second, to save the available history.
4. Find the result in **Kliplerim** or open **Klasörü aç**. New installations use the **ClipCatcher** folder under Windows Videos.
5. Closing the window keeps the app running in the system tray. Right-click the tray icon and choose **Çıkış** to stop capture and exit.

Click the hotkey button to rebind it. Some games and browsers also use F12. If both actions fire, choose a different function key or a combination such as Ctrl+Shift+F9.

### First launch

The app looks for FFmpeg next to the EXE, in its own cache, in Gyan FFmpeg WinGet installations and on PATH. If needed, the first-run dialog offers a one-time download of the [Gyan FFmpeg 9.1 Essentials package](https://github.com/GyanD/codexffmpeg/releases/tag/9.1) (119 MB). It verifies the archive and executable against pinned SHA-256 hashes, then stores only the executable under `%LOCALAPPDATA%\ClipCatcher\tools\9.1`. You can cancel and provide your own trusted build with `ddagrab` and one of the encoders below instead.

ClipCatcher is unsigned. Windows may display a publisher warning. You can check the SHA-256 against the release or build from the source below.

## Start with Windows

The MSI registers ClipCatcher to open in the system tray when you sign in. Switch it off under Windows Settings → Apps → Startup.

## Uninstall

- **MSI** — Open Windows Settings → Apps → Installed apps → ClipCatcher → Uninstall. You can also use **Uygulamayı kaldır…** in ClipCatcher to exit the app and select **ClipCatcher-Uninstall.exe** in File Explorer. Double-click the selected file to start Windows Installer removal. The installer removes the program, Start menu shortcut and cached FFmpeg copy. Settings and favorites remain for future installations.
- **Portable** — The standalone EXE has no Installed apps entry. Select **Uygulamayı kaldır…**. After confirmation the app clears its settings, favorite list and verified FFmpeg download, then shows the executable in Explorer. Delete the selected EXE after the app exits. All copies under the same account share settings.

Both options preserve saved MP4 clips. Exit other copies before removing the shared cache.

## Game compatibility

Capture uses Windows Desktop Duplication. The app does not inject code into games, install drivers or modify security settings. F12 uses Windows Raw Input and the other shortcuts use RegisterHotKey. Game and anti-cheat policies vary. Compatibility with a particular game is not guaranteed.

## Encoder selection

Leave the top dropdown on **Otomatik** to try hardware encoding first. ClipCatcher checks the selected display’s vendor ID to decide which encoder to try first. For a display connected to an AMD adapter it tries AMF first. On hybrid systems the connected display may use the integrated GPU. The label shows the active encoder after one second of encoded video. If no hardware path works, the app tries CPU encoding. You can also select a vendor explicitly. A manual selection stays with that vendor.

| Selection | FFmpeg encoder | Validation |
| --- | --- | --- |
| NVIDIA NVENC | `h264_nvenc` | Tested on Windows 11 with NVIDIA hardware |
| AMD AMF | `h264_amf` | Experimental. Requires a compatible AMD GPU and driver. Hardware validation pending. |
| Intel Quick Sync | `h264_qsv` | Experimental. Requires an enabled QSV-capable GPU and driver. Hardware validation pending. |
| CPU | `libx264` | Tested. Higher CPU usage is possible, especially at 60 FPS. |

For a hybrid laptop, Auto can retry with video frames copied through system memory. CPU encoding still requires a display that Windows Desktop Duplication can capture. Changing encoders clears the history.

## Build from source

For contributors, double-click `src\build.cmd` on Windows with the .NET Framework 4.x x64 compiler installed. The script produces `ClipCatcher.exe` in the project root. No NuGet restore is needed. Compiled binaries are distributed through GitHub Releases. To build the optional per-user installer, set `WIXBIN` to the folder containing WiX 3.14.1 candle.exe and light.exe, then run `installer\build.cmd` after building the EXE.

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

## Screenshots

Press **F9** or select **Ekran görüntüsü al** from the tray menu to save a PNG in the **Ekran görüntüleri** subfolder of your clips folder without opening Snipping Tool. Change the screenshot shortcut next to the instant replay settings. The tray menu shows the active shortcut. If F9 is already taken, ClipCatcher tries Ctrl+Shift+F9.

## Gallery and sharing

Open a clip with **Oynat**, Enter on the selected clip, or double-click to open its trim editor. Drag either trim handle to set the start or end. Click the thumbnail timeline to inspect a frame, or enter exact times in the seconds fields. Choose the audio sources before exporting. Play or pause the selected interval in the editor with those audio sources. While FFmpeg prepares the MP4, the editor shows a percentage when timing data is available and an animated indicator otherwise. If preparation fails, retry with the same selection. A successful export remembers the selected interval for that clip and restores it the next time you open it. Use **Tam klip** to select the full original interval. The source MP4 stays intact. In the ready preview, use **Oynat** or **Duraklat** to check the exported file. Drag the video surface or the corner hint into Discord, or paste the copied MP4 with Ctrl+V. Newly recorded clips carry separate system and microphone tracks when both are enabled. Older clips with one mixed track have one audio switch.

During a temporary display interruption, ClipCatcher keeps the previous available clip until the new capture has rebuilt an equally long history. Frames missed during the interruption cannot be recovered.

![Ready Discord output with its video, drag hint, playback and copy controls](docs/discord-ready.png)

Open **Tüm klipler** for a resizable, scrollable view of the current folder. In a narrow main window, capture settings, recent clips and the recording folder stack vertically. Use **Ctrl+F** to search names or dates, sort by name or date, and click a star to save a favorite. **Favoriler** filters the view. Only visible thumbnails are loaded into a bounded cache.

Select a clip and use **Adı değiştir** or **F2** to rename the actual file. The app keeps its MP4 extension and refuses to overwrite another clip. Favorite paths are stored locally in `%LOCALAPPDATA%\ClipCatcher\favorites.txt`.

![Library with sample clips](docs/library.png)

- Double-click a clip to open the editor and play the selected interval there. Use **Dosyayı göster** to reveal the file in Explorer.
- **İçe aktar** copies an existing MP4 into the current library. Changing the library folder leaves earlier files in place.
- Click the trash icon beside a clip or select a clip and press **Delete**. Review the file name, date and size and confirm to send it to the Windows Recycle Bin. This works on local fixed drives. Imported videos are copies, so deleting a copy leaves its original in place.
- Drag a clip into a Discord conversation, or use **Discord için hazırla** in the editor to prepare the selected interval and open the ready preview. Choose the conversation, paste and review before sending. ClipCatcher never sends a message for you.

## Privacy

The entire selected display is captured, including notifications. System audio can include calls. Make sure everyone involved agrees to recording. The microphone and system audio controls are independent.

Clips stay local unless you share them. Export uses temporary media files in the Windows temp directory, which a crash can leave behind. Settings, including the selected output path, are stored in `%LOCALAPPDATA%\ClipCatcher\settings.xml`. On first run the app can reuse settings from the earlier Klip application. Exit the old app before opening ClipCatcher to avoid duplicate capture.

## Code map

| File | Responsibility |
| --- | --- |
| [Setup.cs](src/Setup.cs) | First-run FFmpeg detection, download and verification |
| [VideoEncoder.cs](src/VideoEncoder.cs) | Encoder selection and FFmpeg video options |
| [History.cs](src/History.cs) | Bounded video blocks and export snapshots |
| [App.cs](src/App.cs) | Settings, tray lifecycle and automatic capture |
| [Replay.cs](src/Replay.cs) | Screen capture, rolling video buffer and MP4 export |
| [Audio.cs](src/Audio.cs) | WASAPI loopback and microphone buffers |
| [Shortcut.cs](src/Shortcut.cs) | F12 handling and shortcut registration |
| [Library.cs](src/Library.cs) | Large gallery, search, favorite clips and renaming |
| [Uninstall.cs](src/Uninstall.cs) | Windows Installer integration and portable cleanup |
| [Studio.cs](src/Studio.cs) and [Brand.cs](src/Brand.cs) | Gallery, notifications and interface drawing |
