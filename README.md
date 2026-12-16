# ROG Key Studio

Give the ROG key above numpad **7** a job. One tap plays **FAH!** Assign your own sounds, shuffle a playlist, launch a Windows shortcut or switch your numpad into a 16-key soundboard.

[**Download for Windows x64**](https://github.com/parsamahdavi48/ROG-Key-Studio/releases/latest/download/ROG-Key-Studio-win-x64.zip) · [Watch with sound](https://github.com/parsamahdavi48/ROG-Key-Studio/releases/tag/v1.0.0) · [Releases](https://github.com/parsamahdavi48/ROG-Key-Studio/releases)

[![A full ASUS keyboard comes into view. A hand presses the ROG key above the numpad and triggers FAH. Click to watch with sound.](media/preview.gif)](https://github.com/parsamahdavi48/ROG-Key-Studio/releases/tag/v1.0.0)

The demo uses [Original fah](https://www.myinstants.com/en/instant/original-fah-91906/) from Myinstants. The Windows app ships with a synthesized version.

Follow the [roadmap](https://github.com/parsamahdavi48/ROG-Key-Studio/milestones) for [v1.4 live performance](https://github.com/parsamahdavi48/ROG-Key-Studio/milestone/1) and [v1.5 voice chat](https://github.com/parsamahdavi48/ROG-Key-Studio/milestone/2).

## Get started

1. Extract the release ZIP on 64-bit Windows with .NET Framework 4.8.
2. Keep the extracted files together, including **fah.wav**, **NAudio.Core.dll** and **NAudio.Wasapi.dll**. Run **ROG-Key-Studio.exe** or run `.\Install.ps1` in PowerShell for a per-user installation with a Start menu shortcut.
3. Tap the ROG key. Click the red waveform in the system tray to change an action, then select **Apply**.

The Windows build is unsigned. The original synthesized FAH effect plays offline. For audio imports, install FFmpeg on PATH or put the full path to `ffmpeg.exe` in `converter.txt` beside the app.

When upgrading, exit Studio from the tray menu and back up **settings.xml** and **Sounds**. Extract the new files into your existing portable folder or rerun the installer. Existing keys use Restart. **Tools → Check for updates** checks the latest stable GitHub release. The optional daily check sends a request to GitHub without including your settings or audio. Updates are installed manually.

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
| Ctrl + Numpad Enter | Replay the last triggered voice once without changing Shuffle or Cycle. |
| Numpad key | Play the assigned sound using that pad's playback behavior. |

### Live playback

Select a key, then open the dropdown between **Set options** and **Import folder**. The button shows the selected key's playback behavior. This is independent of which voice is picked.

| Behavior | Key action |
| --- | --- |
| Restart | Cut to the new voice. Tap again to restart or select the next voice. |
| Hold | Play once and stop early if you release the key. |
| Toggle | Tap to start, then tap again to stop. |
| Loop | Repeat until stopped. |
| Hold to loop | Repeat until you release the key. |
| Overlap | Layer a voice over the current audio, up to 16 voices. |

Triggering a regular pad clears previous layers. Empty keys still give one quiet beep. **Tools → Recently played** lists the last 30 pad voices from this session. **Tools → Find duplicate sounds** compares the audio before trims and groups matching files for review. It never removes files.

**Tools → Floating keypad** controls the screen corner, size, opacity and timeout. By default the overlay appears for four seconds on activation, set changes or pad presses. Pin it while the pad is active or turn it off. Clicks pass through to the application underneath. Exclusive fullscreen applications may hide desktop overlays.

**Tools → Application profiles** associates a program filename such as `Discord.exe` with a saved set. Use **Add or update**, **Done**, then **Apply**. Rules are optional, pause while you have unapplied edits and never enable Sample Pad. Manual switching takes precedence until another app receives focus.

### Record and slice audio

Use **Record** to capture the default computer output or microphone. **Tools → Recorder settings** can enable a global Ctrl + Alt shortcut and select its source. Click **Apply** to activate it. A red recording indicator shows the source and timer. Click it or repeat the shortcut to stop. Recording ends automatically at five minutes or 128 MiB. Capture and processing run locally. Computer audio includes other sounds playing on the selected output.

Review the take, name it and choose trimming, level matching and fades. Save to the library alone or add it directly to a pad. Discarding a take drops its in-memory audio. Saving a take creates a WAV file. Click **Apply** to save assignments and library edits. The recorder and slicer work without FFmpeg.

Click **Slice** and pick a library recording. Studio detects pauses in the full source. Increase the minimum pause to keep nearby phrases together. Lower the dB threshold to include quieter speech. **Detect pauses** recalculates the cuts. Double-click within a clip to split it, drag a boundary or change the millisecond fields, and use **Merge with next** for phrases split too early. Preview and name the clips, uncheck any you want to exclude, then click **Fill pads**. Clips share the original recording and keep separate trims.

### Undo and recovery

Use **Ctrl + Z** and **Ctrl + Y** to undo and redo pending edits. **Apply** or **Revert** starts a fresh edit history. Unsaved changes are stored locally in **studio.draft** after a brief pause. If Studio closes unexpectedly, opening the editor offers to restore them. Recovered changes remain separate from the live settings until you apply them. Audio files are retained when you undo an assignment.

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

Right-click a key or choose **Pad style** from the playback dropdown to select a color, a symbol or an image. **Set options → Set icon** adds an icon to the set selector and tray menu. The bar inside a playing key estimates progress from the trimmed clip duration. Use **Theme** to switch between ROG, Dark and Light. **Apply** saves the chosen appearance.

### Sharing sound packs

**Sound packs** exports the displayed set, including unapplied edits, in one `.rogpack` file. It includes each pad's voices, order, playback behavior, effects, volume, color and icons. Other sets, gesture actions, profiles, library categories, favorites, master volume and theme stay on your PC. Studio 1.4 opens 1.3 packs. A set with new playback behaviors needs 1.4 or later.

- **Export trimmed clips only** writes only the samples inside each voice's trim boundaries. Two different cuts of one recording become separate assets. The recipient cannot extend a cut back into the discarded audio.
- **Export full recordings** includes everything in the source recordings, even sections hidden by trims. Use it when the recipient needs to change the cuts.

Check every voice before sharing. A pack supports up to 1,024 voices, 64 MiB per exported audio file and 256 MiB of uncompressed audio in total.

Choose **Sound packs → Import pack**, drop a pack on Studio or double-click a local pack in File Explorer. The installer registers the file type for your Windows account. With a portable copy, use **Sound packs → Enable double-click opening** once. Import opens a new set for review. Choose **Apply** to keep the set or **Revert** to discard all pending edits. Imported audio stays in the library. Packs open without FFmpeg.

### Managing sets

Use **Set options** to create, duplicate, rename or delete sets. **Apply** saves the displayed set and makes it the current one. **Revert** restores the saved settings. Clearing a pad or deleting a set keeps the audio files. Right-click the tray icon to switch saved sets immediately, stop a sound or return to normal typing. Tray switching leaves unsaved editor changes intact.

The 16 physical keypad keys (digits, decimal, operators and keypad Enter) trigger sounds in place of their usual desktop input, regardless of Num Lock. The number row, separate navigation keys, Num Lock and ordinary Enter keep working. Matching numpad keys on external keyboards also trigger sounds. Software that reads input directly may still receive keypad events. Restarting Studio or reconnecting the keyboard restores normal typing.

Closing the panel keeps the listener running. The tray app restarts the listener after an exit or ten seconds without a heartbeat. Settings, audio imports and diagnostics stay beside the executable.

To uninstall, turn off **Start at sign-in**, choose **Exit** in the tray menu, then remove the app folder and shortcut. Save any imported sounds you want to keep first.

## Build and test

From PowerShell in the repository folder, run the following commands. The first build downloads the pinned NAudio 2.4.0 libraries from NuGet and verifies both package and assembly hashes. The [third-party notice](THIRD-PARTY-NOTICES.txt) accompanies the Windows build. Tests use a temporary folder and simulated key events.

```powershell
.\build.ps1
.\test.ps1
.\test.ps1 -Recovery -Hook -Import -Audio
.\ROG-Key-Studio.exe --show
```

The standard tests include playback mixing, simulated capture formats, slicing, undo, recovery drafts, profiles, library filtering, themes, pack privacy and invalid archives. Extra tests simulate a frozen listener, check keyboard hook registration in pass-through mode and exercise file and folder imports with FFmpeg. **-Audio** tests the Windows playback endpoint with silence. No microphone or desktop recording is started by the tests. The test script prints the temporary folder containing editor screenshots.

Independent project. ASUS and ROG are trademarks of their respective owners.
