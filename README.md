<img src="icon.png" width="80" alt="Red waveform keycap">

# ROG Key Studio

Turn the dedicated ROG key above numpad 7 into a soundboard or app launcher. This Windows tray utility works with compatible ASUS ROG keyboards. It listens to the ASUS vendor-defined HID interface and leaves the keyboard driver in place.

## Build and run

Use 64-bit Windows with .NET Framework 4.8 and Windows PowerShell. Download the repository ZIP and extract it to a writable folder, or clone it with Git. In that folder, run the following commands in PowerShell.

```powershell
.\build.ps1
.\RogKeyChime.exe --show
```

Keep `chime.wav` beside the executable. The included two-note chime works without extra software. To import other audio, install FFmpeg and make `ffmpeg.exe` available on PATH, or put its full path on one line in `converter.txt` beside the executable.

## Configure the key

Select a gesture, choose **Sound**, **Shuffle**, **Launch** or **Off**, then click **Apply**. Use **Preview** to check volume and trim points. Shuffle picks one clip per press. Launch accepts applications and Windows shortcuts.

| Gesture | Timing | Default |
| --- | --- | --- |
| Single press | Immediate when both other gestures are off | Two-note chime |
| Double press | Second press within 300 ms of release | Off |
| Long press | Hold for 600 ms | Off |

Enabling double press adds a 300 ms wait to single presses. Enabling long press defers a short press until release. Use different sounds to hear which gesture fired.

Closing the window keeps the listener running. Click the waveform in the system tray to reopen it, or right-click and choose **Exit** to stop it. **Start at sign-in** is optional. Turn it off before moving the folder.

## Hardware and troubleshooting

The listener targets ASUS `VID_0B05&PID_1837&MI_01&Col01`, report `0x5A`, key code `0x38`. Other laptop models may use different reports. If the panel keeps showing **Reconnecting**, check the hardware IDs in Device Manager.

Two processes are expected. The tray app monitors the listener and restarts it after an exit or ten seconds without a heartbeat. Check `status.txt` and `recovery.log` in the app folder for diagnostics. Settings, imported clips and logs stay in that folder and are ignored by Git.

## Tests

Run `.\test.ps1` to test the default audio and gesture timing in a temporary folder without using a physical keyboard.
