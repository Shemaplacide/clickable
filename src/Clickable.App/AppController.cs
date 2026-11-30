using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Channels;
using System.Windows;
using System.Windows.Threading;
using Clickable.App.Audio;
using Clickable.App.Input;
using Clickable.App.Platform;
using Clickable.App.Profiles;
using Clickable.App.UI;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;
using Clickable.Core.Settings;
using Clickable.Core.Shortcuts;

namespace Clickable.App;

/// <summary>
/// Composition root and lifetime owner. Creates every component, applies settings changes to them, and tears
/// everything down in order on exit. Runs on the WPF UI thread.
/// </summary>
/// <remarks>
/// Data flow: <see cref="KeyboardHook"/> (hook thread) → bounded channel → <see cref="KeySoundDispatcher"/>
/// (background task) → <see cref="AudioEngine"/> → <c>VoiceMixer</c> (audio device thread).
/// The UI only edits <see cref="AppSettings"/> through this class.
/// </remarks>
internal sealed class AppController : IDisposable
{
    private const int KeyEventQueueCapacity = 64;

    private readonly App _app;
    private readonly CommandLineOptions _options;
    private readonly SettingsStore _store = new(AppPaths.SettingsDirectory);
    private readonly DispatcherTimer _saveTimer;
    private readonly ProfileManager _profiles = new();
    private readonly AudioEngine _audio = new();
    private readonly KeySoundDispatcher _dispatcher;
    private readonly KeyboardHook _hook;
    private GlobalHotkey? _hotkey;
    private TrayIcon? _tray;
    private SessionMonitor? _session;
    private MainWindow? _window;
    private MainViewModel? _viewModel;
    private ThemePreference? _appliedTheme;
    private bool? _appliedStartup;
    private bool _exiting;
    private bool _disposed;

    public AppController(App app, CommandLineOptions options)
    {
        _app = app;
        _options = options;
        Theme = new ThemeManager(app);
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => SaveNow();

        // Oldest events are dropped if the dispatcher ever falls behind: stale clicks are worse than none.
        Channel<KeyboardEvent> channel = Channel.CreateBounded<KeyboardEvent>(new BoundedChannelOptions(KeyEventQueueCapacity)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = true,
        });
        Settings = SettingsValidator.Normalize(new AppSettings());
        _dispatcher = new KeySoundDispatcher(channel.Reader, Settings.ToRoutingOptions(), _audio);
        _hook = new KeyboardHook(channel.Writer);
    }

    public AppSettings Settings { get; private set; }

    public ThemeManager Theme { get; }

    public IReadOnlyList<SoundProfileInfo> Profiles => _profiles.Profiles;

    public string ActiveProfileId { get; private set; } = SoundProfileLoader.DefaultProfileId;

    /// <summary>Why the pause shortcut is not active, or null when it is registered (or intentionally empty).</summary>
    public string? ShortcutError { get; private set; }

    public AudioOutputState AudioState => _audio.State;

    public void Start()
    {
        SettingsLoadResult loaded = _store.Load();
        Settings = loaded.Settings;
        DiagnosticLog.Info($"Settings: {loaded.Status}.");

        Theme.Apply(Settings.Theme);
        _appliedTheme = Settings.Theme;

        _profiles.Refresh();
        LoadProfile(Settings.ProfileId);

        _audio.StateChanged += state => _app.Dispatcher.BeginInvoke(() => _viewModel?.ShowAudioState(state));
        _audio.SetMasterVolume(Settings.MasterVolume);
        _audio.Start();

        _dispatcher.Start();
        StartKeyboardHook();

        _hotkey = new GlobalHotkey();
        _hotkey.Pressed += ToggleSounds;
        RegisterShortcutFromSettings();

        _tray = new TrayIcon();
        _tray.ToggleRequested += ToggleSounds;
        _tray.OpenRequested += ShowMainWindow;
        _tray.ExitRequested += Exit;
        _tray.ProfileSelected += id =>
        {
            SetProfile(id);
            _viewModel?.LoadFromSettings();
        };
        _tray.ShowProfiles(Profiles, ActiveProfileId);

        _session = new SessionMonitor();
        _session.KeyStateInvalidated += _dispatcher.RequestKeyStateReset;
        _session.Suspending += _audio.StopAllSounds;
        _session.Resumed += _audio.Reopen;

        ApplyRuntimeSettings();

        bool startHidden = _options.StartMinimized || (_options.IsAutostart && Settings.StartMinimized);
        if (!startHidden || loaded.Status == SettingsLoadStatus.FirstRun && !_options.IsAutostart)
        {
            ShowMainWindow();
        }

        if (loaded.Status is SettingsLoadStatus.RecoveredFromBackup or SettingsLoadStatus.ResetToDefaults)
        {
            _tray.ShowNotification(
                "Clickable settings were repaired",
                loaded.Status == SettingsLoadStatus.RecoveredFromBackup
                    ? "The settings file was damaged, so the previous copy was restored."
                    : "The settings file was damaged, so defaults are in use. The old file was kept for reference.");
        }

        if (loaded.Status != SettingsLoadStatus.Loaded)
        {
            SaveNow();
        }
    }

    /// <summary>Applies a settings change immediately and saves it shortly afterwards.</summary>
    public void Update(Action<AppSettings> change)
    {
        change(Settings);
        Settings = SettingsValidator.Normalize(Settings);
        ApplyRuntimeSettings();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SetSoundsEnabled(bool enabled) => Update(s => s.SoundsEnabled = enabled);

    /// <summary>Pause/resume from the tray or the global shortcut.</summary>
    public void ToggleSounds()
    {
        SetSoundsEnabled(!Settings.SoundsEnabled);
        _viewModel?.LoadFromSettings();
    }

    public void SetProfile(string id)
    {
        LoadProfile(id);
        Update(s => s.ProfileId = ActiveProfileId);
        _tray?.ShowProfiles(Profiles, ActiveProfileId);
    }

    public void Preview(KeyCategory category, double volume) => _audio.Preview(category, volume);

    /// <summary>Changes the pause shortcut. Returns a message for the user if it cannot be used.</summary>
    public string? SetPauseShortcut(string text)
    {
        HotkeyGesture? gesture = null;
        if (text.Length > 0)
        {
            string? parseError = HotkeyGesture.TryParse(text, out gesture);
            if (parseError is not null)
            {
                return parseError;
            }
        }

        string? error = _hotkey?.Register(gesture);
        if (error is not null)
        {
            // Keep the previous working shortcut rather than leaving none.
            RegisterShortcutFromSettings();
            return error;
        }

        ShortcutError = null;
        Update(s => s.PauseShortcut = gesture?.ToString() ?? "");
        return null;
    }

    public void SuspendPauseShortcut() => _hotkey?.Register(null);

    public void ResumePauseShortcut() => RegisterShortcutFromSettings();

    public void RestoreDefaults()
    {
        bool seenExplanation = Settings.HasSeenTrayExplanation;
        Settings = SettingsValidator.Normalize(new AppSettings { HasSeenTrayExplanation = seenExplanation });
        LoadProfile(Settings.ProfileId);
        ApplyRuntimeSettings();
        RegisterShortcutFromSettings();
        SaveNow();
        _tray?.ShowProfiles(Profiles, ActiveProfileId);
        _viewModel?.LoadFromSettings();
    }

    public void ShowMainWindow()
    {
        if (_exiting)
        {
            return;
        }

        if (_window is null)
        {
            _viewModel = new MainViewModel(this);
            _window = new MainWindow(_viewModel, this);
            _window.Closing += OnWindowClosing;
            // If the window is ever really closed, forget it so the next request builds a fresh one
            // (a closed WPF window can never be shown again).
            _window.Closed += (_, _) =>
            {
                _window = null;
                _viewModel = null;
            };
        }
        else
        {
            _viewModel?.LoadFromSettings();
        }

        _window.Show();
        if (_window.WindowState == WindowState.Minimized)
        {
            _window.WindowState = WindowState.Normal;
        }

        BringToFront(_window);
    }

    /// <summary>Minimizes the settings window to the taskbar.</summary>
    public void MinimizeMainWindow()
    {
        if (_window is not null)
        {
            _window.WindowState = WindowState.Minimized;
        }
    }

    /// <summary>Maximizes the settings window, or restores it if it is already maximized.</summary>
    public void ToggleMaximizeMainWindow()
    {
        if (_window is not null)
        {
            _window.WindowState = _window.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }
    }

    /// <summary>
    /// Closes the settings window exactly like the title-bar X: <see cref="OnWindowClosing"/> then hides it to
    /// the notification area (or exits, if close-to-tray is off). Deferred so the button's click finishes first.
    /// </summary>
    public void CloseMainWindow() => _app.Dispatcher.BeginInvoke(() => _window?.Close());

    /// <summary>Stops sounds, releases everything and ends the process.</summary>
    /// <remarks>
    /// Exit can be requested from inside the window's Closing event (the close-to-tray explanation offers
    /// "Exit Clickable instead"). WPF throws if a window is closed again while it is already closing, which in
    /// 1.0.0 left the app running in a half-exited state. The real shutdown is therefore always deferred to a
    /// fresh dispatcher turn, after the Closing event has finished.
    /// </remarks>
    public void Exit()
    {
        if (_exiting)
        {
            return;
        }

        _exiting = true;
        DiagnosticLog.Info("Exit requested.");
        _audio.StopAllSounds();
        SaveNow();
        _app.Dispatcher.BeginInvoke(DispatcherPriority.Normal, () =>
        {
            try
            {
                _window?.Close();
            }
            catch (InvalidOperationException ex)
            {
                DiagnosticLog.Error("Closing the window during exit failed", ex);
            }

            _app.Shutdown();
        });
    }

    /// <summary>
    /// Brings the window in front of other apps. Windows only lets the foreground app take focus, so a
    /// second launch first grants permission (AllowSetForegroundWindow) and this briefly makes the window
    /// topmost, which reliably raises it even when focus cannot be taken.
    /// </summary>
    private static void BringToFront(Window window)
    {
        window.Topmost = true;
        window.Activate();
        window.Topmost = false;
        window.Focus();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _saveTimer.Stop();
        // Order: stop input first, then audio, then UI integrations.
        _hook.Dispose();
        _dispatcher.Dispose();
        _audio.Dispose();
        _hotkey?.Dispose();
        _tray?.Dispose();
        _session?.Dispose();
        Theme.Dispose();
    }

    private void StartKeyboardHook()
    {
        try
        {
            _hook.Start();
        }
        catch (Win32Exception ex)
        {
            DiagnosticLog.Error("Keyboard hook failed", ex);
            MessageBox.Show(
                "Clickable could not start listening to the keyboard, so it cannot play sounds.\n\n" +
                "This can happen when security software or an application-control policy blocks keyboard hooks.\n\n" +
                $"Details: {ex.Message}",
                "Clickable",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    private void LoadProfile(string id)
    {
        LoadedProfile? profile = _profiles.Load(id);
        if (profile is null)
        {
            DiagnosticLog.Error("No sound profile could be loaded.");
            return;
        }

        _audio.SetSoundBank(profile.Bank);
        ActiveProfileId = profile.Info.Id;
    }

    private void RegisterShortcutFromSettings()
    {
        if (_hotkey is null)
        {
            return;
        }

        HotkeyGesture? gesture = null;
        if (Settings.PauseShortcut.Length > 0 && HotkeyGesture.TryParse(Settings.PauseShortcut, out gesture) is string parseError)
        {
            ShortcutError = parseError;
            return;
        }

        ShortcutError = _hotkey.Register(gesture);
    }

    /// <summary>Pushes the current settings into the running components. Cheap; called after every change.</summary>
    private void ApplyRuntimeSettings()
    {
        _dispatcher.UpdateOptions(Settings.ToRoutingOptions());
        _dispatcher.UpdateExcludedApps(Settings.ExcludedApps);
        _audio.SetMasterVolume(Settings.MasterVolume);
        if (!Settings.SoundsEnabled)
        {
            _audio.StopAllSounds();
        }

        _tray?.ShowEnabledState(Settings.SoundsEnabled);

        if (_appliedTheme != Settings.Theme)
        {
            Theme.Apply(Settings.Theme);
            _appliedTheme = Settings.Theme;
        }

        if (_appliedStartup != Settings.StartWithWindows)
        {
            StartupRegistration.Apply(Settings.StartWithWindows);
            _appliedStartup = Settings.StartWithWindows;
        }
    }

    private void SaveNow()
    {
        _saveTimer.Stop();
        try
        {
            _store.Save(Settings);
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException)
        {
            DiagnosticLog.Error("Saving settings failed", ex);
        }
    }

    private void OnWindowClosing(object? sender, CancelEventArgs e)
    {
        if (_exiting)
        {
            return;
        }

        e.Cancel = true;
        if (!Settings.MinimizeToTrayOnClose)
        {
            Exit();
            return;
        }

        if (!Settings.HasSeenTrayExplanation)
        {
            var explanation = new TrayExplanationWindow { Owner = _window };
            explanation.SourceInitialized += (_, _) => Theme.ApplyTitleBar(explanation);
            explanation.ShowDialog();
            Update(s => s.HasSeenTrayExplanation = true);
            if (explanation.ExitRequested)
            {
                Exit();
                return;
            }
        }

        _window?.Hide();
    }
}
