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

The starter set copies single-sound gesture assignments to **7**, **8** and **9**, including their trims and volume. Each copy can be edited independently. Existing 1.1 assignments open in Single mode with their saved levels and trims.

### Keyboard shortcuts

These shortcuts work while Sample Pad is active, including when Studio is in the tray. The green tray icon shows the current set number.

| Keys | Action |
| --- | --- |
| Ctrl + Numpad 1–9 | Switch to that numbered saved set. Missing sets are ignored. |
| Ctrl + Numpad 0 | Stop sound and stay in Sample Pad. |
| Numpad key | Play one voice, replacing the previous sound. Release and tap again to retrigger. |

### Multiple voices on a key

Drop one or more audio files onto a key or select it and click **+ Add**. Adding a second voice to a Single pad switches it to Cycle. Choose a playback mode for each pad.

| Mode | What plays |
| --- | --- |
| Single | The selected voice. Other voices stay in the list. |
| Shuffle | A random voice, skipping the last one when multiple voices are available. |
| Cycle | Each voice in list order, starting again at the top after the last one. |

Use the voice dropdown and arrow buttons to pick and reorder voices. Rename, replace, remove, trim or preview the selected voice. Double-click a pad to preview its selected clip. Drag between keys to swap whole assignments. Hover over a key to see its voice list. Empty or unavailable voices play a short quiet beep.

### Audio controls

The **Smart import** checkboxes apply to new pad and gesture files. By default Studio trims quiet edges, matches the average level of active audio with a peak limit, and adds 3 ms fades to soften clicks. Source files stay untouched. To adjust an existing voice, use **Auto trim**, **Reset trim**, **Match volume** or **Soften edges** next to its waveform. Each voice has its own trim and processing settings.

The pad slider affects every voice on that pad. **Master volume** scales all pads, gestures, previews and empty-pad beeps without changing Windows volume. Preview uses the editor settings immediately. Click **Apply** to save your changes for keyboard playback.

### Sound library and folder imports

Open **Sound library** to browse the audio saved in Studio, including earlier imports. Search by title or category, click a star to mark a favorite and use **Edit details** to rename a sound or type a category. Older unassigned files with no saved title appear as **Saved sound** followed by a short ID. Double-click a sound or press Space in the list to preview it.

Drag a sound from the library onto a key, or select a key and click **Add to Numpad**. Each assignment has its own name, trim and effects. **Import files** adds sounds to the library without assigning them. Click **Apply** to save edits.

Drop a folder on the keypad or choose **Import folder**. Studio sorts the supported audio files in that folder by filename and fills **7, 8, 9, 4, 5, 6, 1, 2, 3, 0, decimal, /, *, −, +, Enter**. Subfolders are skipped. An empty set fills in place. If any key already has audio, Studio creates a new set. Every additional group of 16 gets its own set.

### Appearance

Right-click a key or choose **Pad style** to select a color, a symbol or an image. **Set options → Set icon** adds an icon to the set selector and tray menu. The bar inside a playing key estimates progress from the trimmed clip duration. Use **Theme** to switch between ROG, Dark and Light. **Apply** saves the chosen appearance.

### Sharing sound packs

**Sound packs → Export this set** saves the displayed set, including unapplied edits, in one `.rogpack` file. It includes each pad's voices, order, playback mode, trims, effects, volume, color and icons. Other sets, gesture actions, library categories, favorites, master volume and theme stay on your PC.

**Check the audio before sharing.** The pack includes the full converted recordings, including sections hidden by the trim controls. Studio embeds each referenced file once. A pack supports up to 1,024 voices, 64 MiB per audio file and 256 MiB of uncompressed audio in total.

Choose **Sound packs → Import pack**, drop a pack on Studio or double-click a local pack in File Explorer. The installer registers the file type for your Windows account. With a portable copy, use **Sound packs → Enable double-click opening** once. Import opens a new set for review. Choose **Apply** to keep the set or **Revert** to discard all pending edits. Imported audio stays in the library. Packs open without FFmpeg.

### Managing sets

Use **Set options** to create, duplicate, rename or delete sets. **Apply** saves the displayed set and makes it the current one. **Revert** restores the saved settings. Clearing a pad or deleting a set keeps the audio files. Right-click the tray icon to switch saved sets immediately, stop a sound or return to normal typing. Tray switching leaves unsaved editor changes intact.

The 16 physical keypad keys (digits, decimal, operators and keypad Enter) trigger sounds in place of their usual desktop input, regardless of Num Lock. The number row, separate navigation keys, Num Lock and ordinary Enter keep working. Matching numpad keys on external keyboards also trigger sounds. Software that reads input directly may still receive keypad events. Restarting Studio or reconnecting the keyboard restores normal typing.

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

The standard tests include library filtering, pad styling, themes, sound pack round trips, invalid archive handling and communication between pack openers and Studio. The extra tests simulate a frozen listener, briefly check keyboard hook registration in pass-through mode and exercise file and folder imports with FFmpeg. The test script prints the temporary folder containing editor screenshots.

Independent project. ASUS and ROG are trademarks of their respective owners.
