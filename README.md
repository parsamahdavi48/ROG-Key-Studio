# ROG Key Studio

Give the ROG key above numpad **7** a job. One tap plays **FAH!** Assign your own sounds, shuffle a playlist, launch a Windows shortcut or switch your numpad into a 16-key soundboard.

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

## Sample Pad

Open **Sample Pad** in the sidebar, choose a mode and click **Apply**. Press the physical ROG key to start playing sounds. Press it again to stop playback and return to normal typing.

| Mode | ROG key |
| --- | --- |
| Off (default) | Use the original three gestures. All pad assignments stay saved. |
| Instant toggle | Switch on each press, temporarily pausing the gesture actions. |
| Toggle + gestures | Tap to switch. Double press and hold still use their assigned actions. The 300 ms wait applies when double press is enabled. |

The starter set copies any single-sound gesture assignments to **7**, **8** and **9**, including their trims and volume. Each copy can be edited independently. Select a pad to choose a file, rename it, drag the waveform edges to trim or adjust the volume. You can also drop an audio file onto a key, drag between keys to swap assignments, or double-click a key to preview it. Empty or unavailable sounds play a short quiet beep. Each new press replaces the current sound. Hold a key and it plays only once.

Create, duplicate, rename or delete named sets in the editor. **Apply** saves the displayed set and makes it the current one. **Revert** restores the saved settings. Clearing a pad or deleting a set keeps the audio files. Right-click the tray icon to switch saved sets immediately, stop a sound or return to normal typing. Tray switching leaves unsaved editor changes intact.

The green keypad tray icon means Sample Pad is active. The 16 physical keypad keys (digits, decimal, operators and keypad Enter) trigger sounds in place of their usual desktop input, regardless of Num Lock. The number row, separate navigation keys, Num Lock and ordinary Enter keep working. Matching numpad keys on external keyboards also trigger sounds. Software that reads input directly may still receive keypad events. Restarting Studio or reconnecting the keyboard restores normal typing.

Closing the panel keeps the listener running. The tray app restarts the listener after an exit or ten seconds without a heartbeat. Settings, audio imports and diagnostics stay beside the executable.

To uninstall, turn off **Start at sign-in**, choose **Exit** in the tray menu, then remove the app folder and shortcut. Save any imported sounds you want to keep first.

## Build and test

From Windows PowerShell in the repository folder, run the following commands. Tests use a temporary folder and simulated key events.

```powershell
.\build.ps1
.\test.ps1
.\test.ps1 -Recovery -Hook -Import
.\ROG-Key-Studio.exe --show
```

The extra tests simulate a frozen listener, briefly check keyboard hook registration in pass-through mode, and exercise audio import with FFmpeg. The test script prints the temporary folder containing editor screenshots.

Independent project. ASUS and ROG are trademarks of their respective owners.
