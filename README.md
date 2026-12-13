# ROG Key Studio

Give the ROG key above numpad **7** a job. One tap plays **FAH!** Assign your own sounds, shuffle a playlist or launch a Windows shortcut.

[**Download for Windows x64**](https://github.com/parsamahdavi48/ROG-Key-Studio/releases/latest/download/ROG-Key-Studio-win-x64.zip) · [Watch with sound](https://github.com/parsamahdavi48/ROG-Key-Studio/releases/tag/v1.0.0) · [Releases](https://github.com/parsamahdavi48/ROG-Key-Studio/releases)

[![A full ASUS keyboard comes into view. A hand presses the ROG key above the numpad and triggers FAH. Click to watch with sound.](media/preview.gif)](https://github.com/parsamahdavi48/ROG-Key-Studio/releases/tag/v1.0.0)

The demo uses [Original fah](https://www.myinstants.com/en/instant/original-fah-91906/) from Myinstants. The Windows app ships with a synthesized version.

## Get started

1. Extract the release ZIP on 64-bit Windows with .NET Framework 4.8.
2. Run **ROG-Key-Studio.exe** with **fah.wav** beside it. For a per-user installation with a Start menu shortcut, run `.\Install.ps1` in PowerShell from the extracted folder instead.
3. Tap the ROG key. Click the red waveform in the system tray to change an action, then select **Apply**.

The Windows build is unsigned. The original synthesized FAH effect plays offline. For audio imports, install FFmpeg on PATH or put the full path to `ffmpeg.exe` in `converter.txt` beside the app.

## Compatible keyboards

<img src="media/laptop.png" width="720" alt="Illustration of a gaming laptop with a dedicated numeric keypad and a red waveform on screen">

Look for the ROG key directly above **7**, to the left of **/**. The picture is illustrative. Compatibility depends on the keyboard interface. Check **Device Manager → Human Interface Devices → Properties → Details → Hardware IDs** for `VID_0B05&PID_1837&MI_01&Col01`. The listener expects report `0x5A` and key code `0x38`. Other ROG keyboards may send different events.

## Controls

| Gesture | Timing | First run |
| --- | --- | --- |
| Single | Immediate with the other gestures off | FAH! |
| Double | Second press within 300 ms of release | Off |
| Hold | 600 ms | Off |

Double press adds a 300 ms wait to a single tap. Hold detection waits for release before treating a short press as a tap. Choose **Sound**, **Shuffle**, **Launch** or **Off** for each gesture. Drag the waveform to trim a clip and use **Preview** to check its volume.

Closing the panel keeps the listener running. The tray app restarts the listener after an exit or ten seconds without a heartbeat. Settings, audio imports and diagnostics stay beside the executable.

To uninstall, turn off **Start at sign-in**, choose **Exit** in the tray menu, then remove the app folder and shortcut. Save any imported sounds you want to keep first.

## Build and test

From Windows PowerShell in the repository folder, run the following commands. Tests use a temporary folder and simulated key events.

```powershell
.\build.ps1
.\test.ps1
.\ROG-Key-Studio.exe --show
```

Independent project. ASUS and ROG are trademarks of their respective owners.
