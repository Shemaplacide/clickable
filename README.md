<p align="center"><img src="docs/images/clickable-icon.png" width="96" alt="Clickable icon"></p>

# Clickable

A lightweight Windows 11 app that adds customizable keyboard sounds, with distinct key effects, volume controls,
sound profiles, and system-tray support.

Clickable plays a soft, pleasant sound each time you press a key, in **any** app: Notepad, Word, VS Code, your
browser, chat apps. It keeps working while its window is closed, from the notification area next to the clock.

- **Every key has a recognisable sound.** Typing keys click softly (with natural variation), Enter is deeper,
  Space is softer, Backspace and Delete sound different, Caps Lock rises when turned on and falls when turned
  off, and the four arrows each have their own cue (Up rises, Down falls, Left and Right come from their side).
- **Seven genuinely different profiles:** Soft (rounded, muffled), Mechanical (crisp switch click and
  bottom-out), Minimal (tiny, quiet tonal ticks), Typewriter (type-bar strikes, Enter rings a bell),
  Bubble (soft pops), Wood (hollow wooden knocks) and Retro (old-computer beeps).
- **Comfortable by default:** quiet starting volume, no harsh peaks or long ringing, modifiers play once per
  press, held keys repeat quietly.
- **Private:** works offline, stores nothing you type, no telemetry (see [Privacy](#privacy)).

> **Status:** version 1.1.1. Built and tested automatically on Windows Server 2025 by GitHub Actions. Some
> things (real speakers, sleep/resume, display scaling) still need checking on a real Windows 11 PC; see
> [Test results and limitations](#test-results-and-limitations).

---

## Contents

**For everyone**
[Requirements](#requirements) ·
[Download and install](#download-and-install) ·
[Using Clickable](#using-clickable) ·
[Privacy](#privacy) ·
[Uninstall](#uninstall) ·
[Troubleshooting](#troubleshooting) ·
[Known limitations](#known-limitations)

**For developers**
[How it works](#how-it-works) ·
[Repository structure](#repository-structure) ·
[Building from source](#building-from-source) ·
[Adding a sound profile](#adding-a-sound-profile) ·
[Changing key mappings](#changing-key-mappings) ·
[GitHub Actions and releases](#github-actions-and-releases) ·
[Dependencies and licenses](#dependencies-and-licenses) ·
[Test results and limitations](#test-results-and-limitations)

---

## Requirements

| | |
|---|---|
| Windows | Windows 11 (any edition), or Windows 10 version 1809 or later |
| Processor | 64-bit (x64). Windows on ARM can run it through x64 emulation, but this is untested. |
| Other software | **None.** .NET is bundled inside Clickable; you do not need to install it. |
| Rights | A normal user account. No administrator password is needed to install or run. |
| Disk space | About 180 MB installed |

## Download and install

1. Open the **[latest release](https://github.com/Shemaplacide/clickable/releases/latest)**.
2. Under **Assets**, download **`Clickable-Setup-1.1.1-x64.exe`**.
3. Double-click the downloaded file.
4. **About the Windows warning:** the installer is not code-signed (a signing certificate costs money and was
   not available), so Windows SmartScreen may say *"Windows protected your PC"*. This is normal for new,
   unsigned apps. If you trust this download (you can compare its checksum, below), click **More info**, then
   **Run anyway**. Your other Windows protections stay on.
5. Follow the installer: accept the license, optionally tick **Create a desktop shortcut**, click **Install**.
6. Leave **Launch Clickable** ticked and click **Finish**.

Clickable installs for your Windows account only, into `%LOCALAPPDATA%\Programs\Clickable`, adds itself to the
Start menu, and appears in **Settings → Apps → Installed apps**.

**Portable alternative:** download `Clickable-1.1.1-x64-portable.zip`, right-click it → **Extract All**, open the
extracted `Clickable` folder and run `Clickable.exe`. Nothing is installed; settings are still saved in your
user profile (see [Settings](#where-settings-are-stored)).

### Checking the download (optional)

Each release includes `SHA256SUMS.txt`. In PowerShell, in your Downloads folder:

```powershell
Get-FileHash .\Clickable-Setup-1.1.1-x64.exe -Algorithm SHA256
```

The long code printed must match the line for that file in `SHA256SUMS.txt`.

### Upgrading

Download and run the newer installer. It closes the running Clickable, replaces the program files and keeps
all your settings.

## Using Clickable

### Start it

Open the **Start** menu and click **Clickable**. The settings window opens and sounds start immediately. Try
typing in Notepad.

### Pause and resume

Any of these work:

- Press **Ctrl + Alt + Shift + K** in any app (you can change this shortcut).
- Click the **Keyboard sounds** switch at the top of the window (or press **Ctrl + P** in the window).
- Right-click the Clickable icon next to the clock → **Pause keyboard sounds** / **Resume keyboard sounds**.

When paused, the tray icon turns grey.

### The notification-area (tray) icon

Closing the settings window does **not** stop Clickable: it keeps playing sounds from the notification area
(next to the clock; it may be hidden behind the **^** arrow). The first time you close the window, Clickable
explains this and offers to exit instead.

- **Click** the icon to open settings.
- **Right-click** it for: Open settings, Pause/Resume, Sound profile (Soft, Mechanical, Minimal, Typewriter, Bubble, Wood, Retro), and **Exit
  Clickable**.

**Exit Clickable** (in the tray menu or at the bottom of the window) stops all sounds and closes the program
completely. To have closing the window exit instead, turn off **Close to the notification area**.

Opening Clickable while it is already running just brings its window to the front; only one copy ever runs.

### Settings

| Section | What you can do |
|---|---|
| **Sound** | Master volume (starts at 35%) and sound profile. This volume is Clickable's own; your Windows volume is never changed. |
| **Try it** | Click the box and press keys: the tile for each key's sound category lights up. Nothing you type is shown or kept. Press **Tab** to leave the box. |
| **Sound mapping** *(expand)* | For each kind of key: ▶ preview, volume slider, and **Mute**. Ctrl, Alt and the Windows key are separate. |
| **Typing behavior and excluded apps** *(expand)* | Play on key press (default) or release; what happens while a key is held (quieter, spaced-out repeats by default); whether software-generated keys make sounds; and **excluded apps**, where Clickable stays silent (type a program name like `keepass.exe` and click **Add**). |
| **Startup and window** | **Start with Windows** (off by default), **Start minimized** (when starting with Windows, stay in the tray), **Close to the notification area**, and **Theme** (Windows setting, Light, Dark). Windows contrast themes are followed automatically. |
| **Pause shortcut** | Click the box and press a new combination (it must include Ctrl, Alt or Windows). If another app already uses it, Clickable says so and keeps the old one. **Clear** removes it; **Reset** restores Ctrl+Alt+Shift+K. |
| **About, privacy and licenses** *(expand)* | Version, privacy statement, licenses, and buttons to open the settings folder and the custom-profiles folder. |
| **Restore defaults** | Puts every setting back to how it was on first install (asks first). |

Everything is usable with the keyboard alone (Tab, Shift+Tab, Space, arrows, and the underlined access keys
with Alt) and with screen readers such as Narrator.

### Profiles

| Profile | Character |
|---|---|
| **Soft** (default) | Rounded, muffled "thock". Gentle for long sessions. |
| **Mechanical** | A crisp switch click followed by a brighter bottom-out, like a tactile mechanical keyboard. |
| **Minimal** | Very short, quiet tonal ticks; about 3 dB quieter. |
| **Typewriter** | A hard type-bar strike with a metallic ring; Enter rings the carriage-return bell. |
| **Bubble** | Soft, rounded pops that sweep upwards, like bubbles. |
| **Wood** | Hollow wooden-block knocks with a warm, marimba-like overtone. |
| **Retro** | Short square-wave beeps, like an early home computer; a little quieter. |

Change it in the window or from the tray menu. You can also [add your own](#adding-a-sound-profile).

### Where settings are stored

| What | Where |
|---|---|
| Settings | `%APPDATA%\Clickable\settings.json` |
| Previous settings (automatic backup) | `%APPDATA%\Clickable\settings.json.bak` |
| Custom sound profiles | `%APPDATA%\Clickable\Profiles\` |
| Diagnostic log (no typed content) | `%LOCALAPPDATA%\Clickable\logs\clickable.log` |

Paste a path into the File Explorer address bar to open it. **To reset Clickable**, click **Restore defaults**,
or exit Clickable and delete `%APPDATA%\Clickable\settings.json`.

Settings are saved safely (written to a temporary file first, then swapped in), so a crash or power cut cannot
leave half a file. If the file is ever damaged, Clickable restores the previous copy or falls back to defaults,
keeps the damaged file as `settings.corrupt-<date>.json`, and shows a notification.

## Privacy

Clickable needs to know *that* you pressed a key and *which kind* of key, to choose a sound. That is all it
uses.

- It **does not record, store or send** what you type, key histories, passwords, clipboard contents or
  screenshots. Each key event is examined and immediately discarded.
- It has **no telemetry** and makes **no network connections**. It does not use the microphone or camera.
- The diagnostic log contains only events such as "audio device changed", never keys or text.
- It only **observes** keys: it never blocks, changes or types keys.

Things to be aware of:

- Clickable **cannot reliably tell when you are typing a password**. Use the pause shortcut, or add your
  password manager to **Excluded apps**.
- Audible key sounds can reveal **limited information about your typing** (rhythm, length of words) to people
  or microphones nearby, for example on a video call. Pause Clickable when that matters.

## Uninstall

1. Open **Settings → Apps → Installed apps**.
2. Find **Clickable**, click **⋯** → **Uninstall**, and confirm.
3. Choose whether to **keep your settings** (Yes, if you may reinstall) or delete them (No).

The uninstaller closes Clickable if it is running and removes the **Start with Windows** entry. For the
portable version, exit Clickable and delete its folder (and `%APPDATA%\Clickable` if you want to remove
settings).

## Troubleshooting

**"Clickable ran into an unexpected problem" or clicking Clickable in Start does nothing (version 1.0.0)**
Both came from one bug in 1.0.0, fixed in 1.1.0: choosing **Exit Clickable instead** when closing the window
left the app half-closed. Install 1.1.0 over it; your settings are kept. If 1.0.0 is stuck right now, right-click
the tray icon and choose **Exit Clickable**, or end *Clickable* in Task Manager, then run the new installer.

**No sound at all**
1. Check the switch at the top of the window says sounds are on, and the tray icon is not grey.
2. Check the master volume and the profile's per-key volumes / mutes under **Sound mapping**.
3. Check Windows volume and that the right output device is selected (click the speaker icon next to the clock).
   Clickable plays on the Windows *default* output device.
4. Check the app you are typing in is not in **Excluded apps**.
5. Is the app you are typing in running **as administrator**? See [Known limitations](#known-limitations).
6. If a yellow banner says *No audio output is available*, connect speakers or headphones; Clickable starts
   playing as soon as Windows reports a device.

**Sound stopped after plugging/unplugging headphones, Bluetooth, or waking the PC**
Clickable follows the default device automatically and reopens audio after sleep. If it still stays silent,
right-click the tray icon → **Exit Clickable** and start it again, and please report it with the log file.

**The first key after a long pause is silent**
After 30 seconds without sounds, Clickable pauses its audio stream so it doesn't keep Windows awake. Restarting
takes a few milliseconds on most devices but can take longer on Bluetooth headsets.

**"…is already used by another app" for the shortcut**
Another program registered that key combination first. Choose a different one, for example Ctrl+Alt+F9.

**Clickable doesn't start with Windows**
Make sure **Start with Windows** is on. If the window says it is disabled in Task Manager, open Task Manager →
**Startup apps**, select **Clickable** and click **Enable**.

**The installer or app is blocked ("Windows protected your PC", or it won't run at all)**
- SmartScreen: see step 4 of [Download and install](#download-and-install).
- **Smart App Control** (Windows 11) or a company **application-control policy** (WDAC/AppLocker) may block
  unsigned apps completely, without a "Run anyway" option. Clickable is unsigned, so it cannot run on such PCs
  unless an administrator allows it. Do not turn these protections off just for Clickable.
- Some antivirus products flag keyboard hooks. Clickable only observes keys (see [Privacy](#privacy)); if your
  security software blocks it, ask your administrator rather than disabling protection.

**Settings were reset unexpectedly**
The settings file was probably damaged. The old file is kept as `settings.corrupt-<date>.json` in
`%APPDATA%\Clickable`.

**Collecting information for a bug report**
Attach `%LOCALAPPDATA%\Clickable\logs\clickable.log`. It contains no typed content.

## Known limitations

- **Administrator windows:** Windows does not let normal apps observe keys while a program running as
  administrator has focus, so those keys are silent. Clickable deliberately does not run as administrator.
- **Secure screens:** no sounds on the sign-in and lock screens, Ctrl+Alt+Del, or UAC prompts.
- **Remote Desktop / virtual machines:** keys typed into a remote session window may or may not be seen
  depending on the client's keyboard settings. To hear sounds for typing *inside* a remote PC, run Clickable
  there.
- **Media and Fn keys:** volume, media and browser keys are intentionally silent. Fn combinations handled by the
  keyboard's firmware (brightness, etc.) never reach Windows.
- **Software-generated keys** (on-screen keyboard, macros, remappers, some input methods) are silent unless you
  enable them under **Typing behavior**; this prevents double sounds.
- **Caps Lock cue:** the on/off cue is chosen from Windows' Caps Lock state; tools that change Caps Lock
  behaviour may confuse it.
- **Passwords:** Clickable cannot detect password fields (see [Privacy](#privacy)).
- **Unsigned:** the installer and app are not code-signed (see [Troubleshooting](#troubleshooting)).
- **x64 only.** No native ARM64 build yet.

---

# For developers

## How it works

```
 Windows ──WH_KEYBOARD_LL──▶ KeyboardHook ──bounded channel──▶ KeySoundDispatcher ──▶ AudioEngine ──▶ VoiceMixer ──▶ WASAPI
            (hook thread)     copies vk code,     (64 events,     (background task)     selects a       (audio device
                              flags, time         drop oldest)    KeySoundRouter:       variant,        thread: mixes,
                              → never blocks                      repeats, mute,        queues voice    limits, outputs)
                                                                  exclusions, age
```

1. **`KeyboardHook`** installs a low-level keyboard hook on its own thread with a message loop. The callback
   copies the virtual-key code, scan code, up/down, "injected" flag and a timestamp into a bounded channel and
   immediately passes the event on (`CallNextHookEx`). It never blocks or modifies input; Windows removes hooks
   that respond slowly, so it does nothing else.
2. **`KeySoundDispatcher`** reads the channel on a background task. **`KeySoundRouter`** (in `Clickable.Core`)
   decides whether the event should sound: it classifies the key (`KeyClassifier`), tracks held keys to tell
   first presses from auto-repeats (`RepeatFilter`, with stuck-key protection), applies mute/volume and play-on
   settings, and picks the sound slot (e.g. Caps Lock on/off). The dispatcher then skips events older than 150
   ms and apps on the exclusion list.
3. **`AudioEngine`** picks a variant from the active profile's **`SoundBank`** (ordinary keys get slight pitch
   and level variation) and queues it in the **`VoiceMixer`**. It owns the WASAPI output (NAudio
   `WasapiPlayer`, shared mode, Windows' automatic stream routing to follow the default device), reopens it
   after errors or sleep, and pauses the stream when idle so it never keeps the PC awake.
4. **`VoiceMixer`** runs on the audio device's real-time thread. It mixes at most 10 voices, discards requests
   older than 120 ms instead of building a backlog, fades voices out when paused, applies master volume and a
   soft limiter so the output never clips. It never allocates or waits.

Settings flow the other way: the WPF window edits `AppSettings` through **`AppController`**, which publishes
immutable snapshots to the dispatcher and mixer and saves the file shortly after.

## Repository structure

| Path | Responsibility |
|---|---|
| `src/Clickable.Core/` | Platform-neutral logic, fully unit-tested on any OS |
| `  Keyboard/` | `VirtualKeys`, `KeyClassifier` (key → category), `RepeatFilter`, `KeySoundRouter`, `KeyCategory`/`SoundSlot` |
| `  Audio/` | `VoiceMixer` (real-time mixing, limits, limiter), `WavFile` (strict WAV reader/writer), `LoudnessNormalizer`, `SoundClip` |
| `  Profiles/` | `profile.json` model, `SoundProfileLoader` (discovery, validation, fallback), `SoundBank` (variation) |
| `  Settings/` | `AppSettings`, `SettingsValidator`, `SettingsStore` (atomic save, corruption recovery, versioning) |
| `  Shortcuts/` | `HotkeyGesture` (parse/validate the pause shortcut) |
| `src/Clickable.App/` | The Windows app (WPF, .NET 10) |
| `  Input/` | `KeyboardHook`, `KeySoundDispatcher`, `ForegroundAppDetector` (excluded apps) |
| `  Audio/` | `AudioEngine` (WASAPI lifecycle), `MixerWaveProvider` |
| `  Platform/` | Tray icon, single instance, Start with Windows, global hotkey, sleep/lock monitor, themes, paths, log |
| `  UI/` | Settings window (XAML), view models, first-close explanation dialog |
| `  Themes/` | Light, dark and high-contrast palettes, shared styles |
| `  Interop/NativeMethods.cs` | All Win32 calls, source-generated with `[LibraryImport]` |
| `  SelfTest/` | `Clickable.exe --self-test report.json`, used by CI on real Windows |
| `  AppController.cs` | Creates and connects every component; applies settings; orderly shutdown |
| `  Assets/` | Icon and the seven built-in sound profiles |
| `tests/Clickable.Core.Tests/` | xUnit tests for everything in Core, plus checks on the shipped sound files |
| `tools/Clickable.AssetGenerator/` | Synthesises all sounds and draws the icon (deterministic) |
| `installer/Clickable.iss` | Inno Setup script |
| `scripts/build-release.ps1` | Build → test → publish → ZIP → installer → checksums |
| `scripts/test-installer.ps1` | Install / launch / upgrade / uninstall checks (CI) |
| `.github/workflows/build.yml` | Windows CI and releases |
| `docs/` | Asset sources/licenses, test report |

## Building from source

### Prerequisites

- **Windows 10/11 x64** (to run the app; the code also *builds* on Linux/macOS, useful for running tests).
- **.NET 10 SDK** (10.0.100 or later feature band, see `global.json`): <https://dotnet.microsoft.com/download/dotnet/10.0>
  or `winget install Microsoft.DotNet.SDK.10`
- **Inno Setup 6** (only to build the installer): <https://jrsoftware.org/isdl.php> or
  `winget install JRSoftware.InnoSetup`
- **PowerShell 7** for the scripts: `winget install Microsoft.PowerShell`
- Optional: Visual Studio 2022 17.14+ or VS Code with C# Dev Kit.

### Commands

Run from the repository folder:

```powershell
git clone https://github.com/Shemaplacide/clickable.git
cd clickable

dotnet restore Clickable.slnx                  # download pinned dependencies
dotnet build Clickable.slnx -c Release         # compile everything
dotnet test Clickable.slnx -c Release          # run the unit tests
dotnet run --project src/Clickable.App         # start the app (Debug)

# Self-contained app folder (no .NET needed on the target PC):
dotnet publish src/Clickable.App/Clickable.App.csproj -c Release -r win-x64 --self-contained true -p:PublishReadyToRun=true -o artifacts/publish/Clickable

# Everything a release needs (installer, portable ZIP, SHA256SUMS.txt) in .\artifacts:
pwsh scripts/build-release.ps1
pwsh scripts/build-release.ps1 -Version 1.0.1 -SkipInstaller   # variations

# Automated checks on this PC (writes a JSON report; injects harmless F24 key presses):
artifacts\publish\Clickable\Clickable.exe --self-test self-test.json
```

`scripts/test-installer.ps1` installs and uninstalls Clickable for the current user; only run it on a test
machine or VM.

The version number lives in `Directory.Build.props` (`<Version>`); dependency versions are pinned in
`Directory.Packages.props`. Warnings are treated as errors.

## Adding a sound profile

A profile is a folder containing WAV files and a `profile.json`:

```json
{
  "schemaVersion": 1,
  "id": "typewriter",
  "name": "Typewriter",
  "description": "Old-fashioned clack.",
  "gainDb": 0,
  "sounds": {
    "Typing":     { "files": ["key-1.wav", "key-2.wav", "key-3.wav"] },
    "Enter":      { "files": ["bell.wav"], "gainDb": -3 },
    "ArrowLeft":  { "files": ["nav.wav"], "pan": -0.45 },
    "ArrowRight": { "files": ["nav.wav"], "pan": 0.45 }
  }
}
```

- **Slots:** `Typing`, `Enter`, `Space`, `Backspace`, `Delete`, `Tab`, `Escape`, `CapsLockOn`, `CapsLockOff`,
  `Shift`, `Ctrl`, `Alt`, `Windows`, `ArrowUp`, `ArrowDown`, `ArrowLeft`, `ArrowRight`. Missing slots use the
  Soft profile's sound (or your `Typing` sound). "Other keys" use `Typing`.
- **Files:** WAV, 16- or 24-bit PCM or 32-bit float, mono or stereo, 8–192 kHz, up to 2 seconds and 4 MB
  each (shorter than 150 ms is best). Several files in a slot are used in turn for variety.
- **id:** lowercase letters, digits and dashes; must not clash with a built-in id.
- Loudness is normalised when loading, so you don't need to match levels exactly; `gainDb` adjusts the result.

**For yourself:** put the folder in `%APPDATA%\Clickable\Profiles\` (About → **Open custom profiles folder**)
and restart Clickable. Invalid files are skipped and noted in the log.

**Built in:** add the folder under `src/Clickable.App/Assets/Sounds/`. For synthesised sounds, add a design to
`tools/Clickable.AssetGenerator/SoundDesigns.cs` and run `dotnet run --project tools/Clickable.AssetGenerator`.
Update `BundledProfilesTests` if the number of profiles changes.

## Changing key mappings

- **Which key belongs to which category:** `KeyClassifier.Classify` in
  `src/Clickable.Core/Keyboard/KeyClassifier.cs` (Windows virtual-key codes are listed in `VirtualKeys.cs`).
- **A new category:** add it to `KeyCategory` (and a `SoundSlot` if it needs its own sound), map it in
  `SoundSlots`, give it a default volume in `AppSettings.DefaultVolumeFor`, a name and description in
  `CategoryViewModel.Describe`, a tile label in `MainViewModel.TileLabel`, and sounds in each profile.
  Settings files keep working because categories are stored by name.
- **Repeat behaviour:** `KeySoundRouter` and `KeyClassifier.SuppressesRepeats`.

Add or update tests in `tests/Clickable.Core.Tests/Keyboard/` for any change.

## GitHub Actions and releases

`.github/workflows/build.yml` runs on every push to `main`, on pull requests, and on version tags, using a
GitHub-hosted **windows-2025** runner:

1. Installs the .NET SDK from `global.json` and Inno Setup (pinned version).
2. Runs `scripts/build-release.ps1`: restore, build, unit tests, self-contained publish, portable ZIP,
   installer, `SHA256SUMS.txt`.
3. Runs `Clickable.exe --self-test` on the published app (real keyboard hook, audio, performance).
4. Runs `scripts/test-installer.ps1`: install, launch, single instance, upgrade over a running copy, uninstall.
5. Uploads the packages and test reports as workflow artifacts (Actions tab → run → **Artifacts**).

**To publish a release**, bump `<Version>` in `Directory.Build.props`, commit, then tag:

```powershell
git tag v1.0.1
git push origin v1.0.1
```

The tag runs the same checks; only if they all pass, a separate `release` job (the only one with write
permission) verifies the checksums and creates the GitHub Release with the installer, portable ZIP and
`SHA256SUMS.txt`.

**Without pushing a tag:** on GitHub open **Actions**, then **Build**, then **Run workflow**. Choose `main`, tick
**Also publish a GitHub Release** and run it. The workflow creates the tag `v<Version>` from the version in
`Directory.Build.props`, and it refuses if that tag already exists. Versions 1.0.0, 1.1.0 and 1.1.1 were released this way.

**Code signing (optional):** add repository secrets `SIGNING_CERTIFICATE_BASE64` (a base64-encoded `.pfx`) and
`SIGNING_CERTIFICATE_PASSWORD`. The workflow then signs `Clickable.exe` and the installer with `signtool`;
without them it builds unsigned artifacts and says so. Secrets are never written to the repository or logs.
*This signing path has not been exercised, because no certificate is configured.*

## Dependencies and licenses

- Clickable: **MIT License**, see [LICENSE](LICENSE).
- Third-party components (NAudio, .NET) and their licenses: [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
- Sounds and icon: original, generated by code in this repository, MIT; see [docs/ASSETS.md](docs/ASSETS.md).

| Package | Version | Why |
|---|---|---|
| [NAudio.Wasapi](https://github.com/naudio/NAudio) | 3.3.0 | Maintained .NET wrapper for Windows' low-latency WASAPI audio, with default-device stream routing |
| .NET / WPF / Windows Forms | 10 (LTS, supported until November 2028) | Runtime and UI; Windows Forms is used only for the tray icon |
| xUnit, Microsoft.NET.Test.Sdk | 2.9.3, 18.12.0 | Tests only |
| Inno Setup | 6.7.4 | Installer compiler (build only) |

## Test results and limitations

See **[docs/TESTING.md](docs/TESTING.md)** for what was tested automatically, the measured CPU, memory and
latency figures, and the manual checks that still need a real Windows 11 PC.
