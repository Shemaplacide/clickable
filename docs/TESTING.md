# Testing Clickable

This page records what has actually been tested, how, and with what result. It also lists the checks that
still need a real person at a real Windows 11 PC. Nothing here is claimed as tested unless it ran.

## 1. Automated tests (every push, GitHub Actions)

The workflow `.github/workflows/build.yml` runs on a GitHub-hosted **Windows Server 2025** runner
(`windows-2025`, Windows build 10.0.26100, 4 virtual CPUs). That is the same Windows code base as
Windows 11 24H2, but it is a server without speakers, a physical keyboard or a signed-in desktop user
watching the screen.

### 1.1 Unit tests (`tests/Clickable.Core.Tests`, 117 tests)

| Area | What is checked |
| --- | --- |
| Key classification | Letters, digits, punctuation, Enter, Space, Shift, Ctrl, Alt, Win, Caps Lock, all four arrows, Backspace, Delete, Tab, Escape, numpad, function keys, AltGr's fake Ctrl |
| Repeats and held keys | Modifiers never repeat while held; other keys follow Off / Throttled / Every; key-up after a long hold; stale held keys are released after 1.5 s; state reset after sleep or lock |
| Routing | Caps Lock on/off sounds, per-category mute and volume, key-down vs key-up mode, injected events ignored |
| WAV reading | 16/24-bit PCM, 32-bit float, extensible headers, truncated or oversized files, wrong formats rejected with a clear error |
| Loudness | Normalisation reaches the target level, peaks never exceed the ceiling |
| Mixer | Overlapping voices, voice limit with fade-out stealing, stale starts dropped, soft limiter prevents clipping, silence when idle |
| Profiles | Bundled Soft, Mechanical and Minimal load with no warnings, every slot has audio, profiles are measurably different, missing or broken files fall back safely, unsafe file names rejected |
| Settings | Defaults, validation and clamping, unknown values tolerated, atomic save, corrupted file recovered and kept as `settings.corrupt-*.json`, newer-version files backed up, excluded app names cleaned |
| Shortcuts | Parsing and formatting, invalid and reserved combinations rejected |

### 1.2 Built-app self-test (`Clickable.exe --self-test`)

The published app is run once from the portable folder and once after installing. It checks the real
Windows code paths and writes a JSON report (uploaded as a workflow artifact). Results from the CI run of
commit `59a253a`:

| Check | Result |
| --- | --- |
| Bundled profiles load | Pass, 0 warnings |
| Corrupted settings recovered | Pass |
| Low-level keyboard hook installs | Pass |
| Injected key presses seen by the hook (F24, which no app uses) | 100 of 100 |
| Hook latency (key press to hook callback) | median 0 ms, p95 1 ms, max 3 ms |
| Dispatch latency (hook to sound scheduled) | median 0 ms, p95 1 ms, max 6 ms |
| Mixer cost per 10 ms audio buffer | 13.5 µs (about 0.14% of one core) |
| Audio output device | None on the runner, so real playback was **not** tested |
| Idle CPU after start-up | 0.23% of total CPU |
| Memory | 48 MB working set, 19 MB private, 0.8 MB managed heap |

### 1.3 Installer test (`scripts/test-installer.ps1`)

Run against the built `Clickable-Setup-<version>-x64.exe` on the runner, as a standard per-user install:

- Silent install succeeds without administrator rights, into `%LOCALAPPDATA%\Programs\Clickable`.
- Three sound profiles installed, Start menu shortcut created.
- Listed in Installed apps with name, version, publisher SHEMA and icon; file version matches.
- Installed app self-test passes.
- App starts, creates its settings, a second launch does not start a second copy, `--exit` stops it.
- Installing again over a running copy stops it first and keeps the settings.
- Uninstall removes the files, the shortcut, the Installed apps entry and the Start with Windows entry,
  and removes settings when asked (`/REMOVESETTINGS`; interactive uninstall asks instead).

See the latest workflow run on the repository's **Actions** tab for the current pass/fail list.

## 2. Manual tests still to do on a real Windows 11 PC

These need speakers, a person, or real hardware, so they have **not** been done yet. The target is an
HP EliteBook x360 1040 G6 on Windows 11 Pro.

| # | Test | How | Expected |
| --- | --- | --- | --- |
| 1 | Install from the downloaded file | Run the installer, accept SmartScreen's **More info, Run anyway** | Installs without an admin prompt, app opens |
| 2 | Sounds while typing | Type in Notepad, a browser and Word | A sound per key, quiet by default, no lag |
| 3 | Rapid typing | Type as fast as possible, mash several keys | No crackle, no missing sounds, no build-up |
| 4 | Special keys | Press Enter, Space, Backspace, Delete, Tab, Esc, each arrow, Caps Lock on and off | Each has its own recognisable sound |
| 5 | Held keys | Hold Shift, Ctrl; hold a letter | Modifier plays once; letter repeats as set |
| 6 | Profiles | Switch Soft, Mechanical, Minimal | Clearly different sounds |
| 7 | Pause | Use the switch, the tray menu and Ctrl+Alt+Shift+K | Sounds stop and start; tray icon greys out |
| 8 | Shortcut conflict | Set a shortcut another app already uses | Clickable explains it could not register it |
| 9 | Tray | Close the window, read the first-time tip, reopen from tray, Exit | Exit fully closes the app (check Task Manager) |
| 10 | Start with Windows | Turn on, sign out and in; turn off | Starts minimised in the tray only when on |
| 11 | Headphones and Bluetooth | Plug in or connect while typing, then remove | Sound follows the default device within a second or two |
| 12 | Sleep and resume | Sleep the laptop while typing, wake it | No stuck keys, sounds work, laptop was able to sleep |
| 13 | Lock screen and UAC | Lock (Win+L) and type a password; open an admin prompt | No sounds on secure screens (expected limitation) |
| 14 | Excluded apps | Add `notepad.exe`, type in Notepad | No sounds in Notepad, sounds elsewhere |
| 15 | Display scaling | Settings, Display, Scale at 100, 125, 150, 200% | Window sharp, nothing cut off, scrolls when needed |
| 16 | Themes | Light, Dark, System, a contrast theme | Readable in all |
| 17 | Keyboard and Narrator | Use only Tab, arrows and Space; turn on Narrator | Every control reachable and announced |
| 18 | Upgrade | Install a newer version over this one | Settings kept |
| 19 | Uninstall | Settings, Apps, Installed apps, Clickable, Uninstall | Asks about settings, removes everything else |

If anything fails, please open an issue with what you did and the log from `%LOCALAPPDATA%\Clickable\logs\clickable.log`.
