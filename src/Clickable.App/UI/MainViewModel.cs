using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Windows.Input;
using System.Windows.Threading;
using Clickable.App.Audio;
using Clickable.App.Platform;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;
using Clickable.Core.Settings;
using Clickable.Core.Shortcuts;

namespace Clickable.App.UI;

/// <summary>A choice in a combo box.</summary>
internal sealed record Option<T>(T Value, string Label)
{
    public override string ToString() => Label;
}

/// <summary>
/// State and commands for the settings window. Every user change is passed to <see cref="AppController"/>,
/// which applies it immediately and saves it; the view model never touches services directly.
/// </summary>
internal sealed class MainViewModel : ObservableObject
{
    private const long TileLitMs = 280;

    private readonly AppController _controller;
    private readonly DispatcherTimer _tileTimer;
    private bool _loading;
    private bool _soundsEnabled;
    private double _masterVolumePercent;
    private SoundProfileInfo? _selectedProfile;
    private Option<RepeatMode>? _selectedRepeat;
    private Option<PlayOnMode>? _selectedPlayOn;
    private Option<ThemePreference>? _selectedTheme;
    private bool _playInjectedKeys;
    private bool _startWithWindows;
    private bool _startMinimized;
    private bool _minimizeToTrayOnClose;
    private string _newExcludedApp = "";
    private string _excludedAppError = "";
    private string _pauseShortcutText = "";
    private string _shortcutMessage = "";
    private bool _shortcutHasError;
    private string _audioStatus = "";
    private string _capsLockState = "";

    public MainViewModel(AppController controller)
    {
        _controller = controller;
        Categories = new ObservableCollection<CategoryViewModel>(
            Enum.GetValues<KeyCategory>().Select(c => new CategoryViewModel(c, OnCategoryChanged, OnPreview)));
        KeyTiles = new ObservableCollection<KeyTileViewModel>(Enum.GetValues<KeyCategory>().Select(c => new KeyTileViewModel(c, TileLabel(c))));

        ToggleSoundsCommand = new RelayCommand(() => SoundsEnabled = !SoundsEnabled);
        AddExcludedAppCommand = new RelayCommand(AddExcludedApp);
        RemoveExcludedAppCommand = new RelayCommand(p => RemoveExcludedApp(p as string));
        ClearShortcutCommand = new RelayCommand(() => ApplyShortcut(""));
        ResetShortcutCommand = new RelayCommand(() => ApplyShortcut(AppSettings.DefaultPauseShortcut));
        RestoreDefaultsCommand = new RelayCommand(() => RestoreDefaultsRequested?.Invoke());
        OpenSettingsFolderCommand = new RelayCommand(() => OpenFolder(AppPaths.SettingsDirectory));
        OpenProfilesFolderCommand = new RelayCommand(() =>
        {
            System.IO.Directory.CreateDirectory(AppPaths.UserProfilesDirectory);
            OpenFolder(AppPaths.UserProfilesDirectory);
        });
        ExitCommand = new RelayCommand(_controller.Exit);
        MinimizeCommand = new RelayCommand(_controller.MinimizeMainWindow);
        ToggleMaximizeCommand = new RelayCommand(_controller.ToggleMaximizeMainWindow);
        CloseWindowCommand = new RelayCommand(_controller.CloseMainWindow);

        _tileTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) };
        _tileTimer.Tick += (_, _) => FadeTiles();

        LoadFromSettings();
    }

    /// <summary>Raised when the user asks to restore defaults; the window confirms first.</summary>
    public event Action? RestoreDefaultsRequested;

    public ObservableCollection<CategoryViewModel> Categories { get; }

    public ObservableCollection<KeyTileViewModel> KeyTiles { get; }

    public ObservableCollection<SoundProfileInfo> Profiles { get; } = new();

    public ObservableCollection<string> ExcludedApps { get; } = new();

    public IReadOnlyList<Option<RepeatMode>> RepeatOptions { get; } = new[]
    {
        new Option<RepeatMode>(RepeatMode.Throttled, "Quieter, spaced-out repeats (recommended)"),
        new Option<RepeatMode>(RepeatMode.Every, "Every repeat"),
        new Option<RepeatMode>(RepeatMode.Off, "No repeat sounds"),
    };

    public IReadOnlyList<Option<PlayOnMode>> PlayOnOptions { get; } = new[]
    {
        new Option<PlayOnMode>(PlayOnMode.KeyDown, "When a key is pressed (recommended)"),
        new Option<PlayOnMode>(PlayOnMode.KeyUp, "When a key is released"),
    };

    public IReadOnlyList<Option<ThemePreference>> ThemeOptions { get; } = new[]
    {
        new Option<ThemePreference>(ThemePreference.System, "Use Windows setting"),
        new Option<ThemePreference>(ThemePreference.Light, "Light"),
        new Option<ThemePreference>(ThemePreference.Dark, "Dark"),
    };

    public ICommand ToggleSoundsCommand { get; }

    public ICommand AddExcludedAppCommand { get; }

    public ICommand RemoveExcludedAppCommand { get; }

    public ICommand ClearShortcutCommand { get; }

    public ICommand ResetShortcutCommand { get; }

    public ICommand RestoreDefaultsCommand { get; }

    public ICommand OpenSettingsFolderCommand { get; }

    public ICommand OpenProfilesFolderCommand { get; }

    public ICommand ExitCommand { get; }

    public ICommand MinimizeCommand { get; }

    public ICommand ToggleMaximizeCommand { get; }

    public ICommand CloseWindowCommand { get; }

    public string VersionText { get; } = "Version " + (Assembly.GetExecutingAssembly()
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "unknown");

#pragma warning disable CA1822 // Instance property so XAML can bind to it.
    public string SettingsFolder => AppPaths.SettingsDirectory;
#pragma warning restore CA1822

    public bool SoundsEnabled
    {
        get => _soundsEnabled;
        set
        {
            if (SetField(ref _soundsEnabled, value))
            {
                OnPropertyChanged(nameof(StatusText));
                if (!_loading)
                {
                    _controller.SetSoundsEnabled(value);
                }
            }
        }
    }

    public string StatusText
    {
        get
        {
            string shortcut = _pauseShortcutText.Length > 0 ? $" Press {_pauseShortcutText} anywhere to pause or resume." : "";
            return _soundsEnabled ? "Keyboard sounds are on." + shortcut : "Keyboard sounds are paused." + shortcut;
        }
    }

    public double MasterVolumePercent
    {
        get => _masterVolumePercent;
        set
        {
            if (SetField(ref _masterVolumePercent, Math.Round(Math.Clamp(value, 0, 100))) && !_loading)
            {
                _controller.Update(s => s.MasterVolume = _masterVolumePercent / 100);
            }
        }
    }

    public SoundProfileInfo? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (SetField(ref _selectedProfile, value) && value is not null && !_loading)
            {
                _controller.SetProfile(value.Id);
            }
        }
    }

    public Option<RepeatMode>? SelectedRepeat
    {
        get => _selectedRepeat;
        set
        {
            if (SetField(ref _selectedRepeat, value) && value is not null && !_loading)
            {
                _controller.Update(s => s.Repeat = value.Value);
            }
        }
    }

    public Option<PlayOnMode>? SelectedPlayOn
    {
        get => _selectedPlayOn;
        set
        {
            if (SetField(ref _selectedPlayOn, value) && value is not null && !_loading)
            {
                _controller.Update(s => s.PlayOn = value.Value);
            }
        }
    }

    public Option<ThemePreference>? SelectedTheme
    {
        get => _selectedTheme;
        set
        {
            if (SetField(ref _selectedTheme, value) && value is not null && !_loading)
            {
                _controller.Update(s => s.Theme = value.Value);
            }
        }
    }

    public bool PlayInjectedKeys
    {
        get => _playInjectedKeys;
        set
        {
            if (SetField(ref _playInjectedKeys, value) && !_loading)
            {
                _controller.Update(s => s.PlayInjectedKeys = value);
            }
        }
    }

    public bool StartWithWindows
    {
        get => _startWithWindows;
        set
        {
            if (SetField(ref _startWithWindows, value) && !_loading)
            {
                _controller.Update(s => s.StartWithWindows = value);
                OnPropertyChanged(nameof(StartupDisabledByWindows));
            }
        }
    }

    /// <summary>True when Task Manager has disabled the startup entry, so the checkbox alone has no effect.</summary>
    public bool StartupDisabledByWindows => _startWithWindows && StartupRegistration.IsDisabledInTaskManager();

    public bool StartMinimized
    {
        get => _startMinimized;
        set
        {
            if (SetField(ref _startMinimized, value) && !_loading)
            {
                _controller.Update(s => s.StartMinimized = value);
            }
        }
    }

    public bool MinimizeToTrayOnClose
    {
        get => _minimizeToTrayOnClose;
        set
        {
            if (SetField(ref _minimizeToTrayOnClose, value) && !_loading)
            {
                _controller.Update(s => s.MinimizeToTrayOnClose = value);
            }
        }
    }

    public string NewExcludedApp
    {
        get => _newExcludedApp;
        set => SetField(ref _newExcludedApp, value);
    }

    public string ExcludedAppError
    {
        get => _excludedAppError;
        private set => SetField(ref _excludedAppError, value);
    }

    public string PauseShortcutText
    {
        get => _pauseShortcutText;
        private set
        {
            if (SetField(ref _pauseShortcutText, value))
            {
                OnPropertyChanged(nameof(StatusText));
            }
        }
    }

    public string ShortcutMessage
    {
        get => _shortcutMessage;
        private set => SetField(ref _shortcutMessage, value);
    }

    public bool ShortcutHasError
    {
        get => _shortcutHasError;
        private set => SetField(ref _shortcutHasError, value);
    }

    public string AudioStatus
    {
        get => _audioStatus;
        private set
        {
            if (SetField(ref _audioStatus, value))
            {
                OnPropertyChanged(nameof(HasAudioStatus));
            }
        }
    }

    public bool HasAudioStatus => _audioStatus.Length > 0;

    public string CapsLockState
    {
        get => _capsLockState;
        private set => SetField(ref _capsLockState, value);
    }

    /// <summary>Copies the current settings into the view model (start-up, restore defaults, tray changes).</summary>
    public void LoadFromSettings()
    {
        _loading = true;
        try
        {
            AppSettings settings = _controller.Settings;
            SoundsEnabled = settings.SoundsEnabled;
            MasterVolumePercent = settings.MasterVolume * 100;

            Profiles.Clear();
            foreach (SoundProfileInfo profile in _controller.Profiles)
            {
                Profiles.Add(profile);
            }

            SelectedProfile = Profiles.FirstOrDefault(p => p.Id == _controller.ActiveProfileId) ?? Profiles.FirstOrDefault();
            SelectedRepeat = RepeatOptions.First(o => o.Value == settings.Repeat);
            SelectedPlayOn = PlayOnOptions.First(o => o.Value == settings.PlayOn);
            SelectedTheme = ThemeOptions.First(o => o.Value == settings.Theme);
            PlayInjectedKeys = settings.PlayInjectedKeys;
            StartWithWindows = settings.StartWithWindows;
            StartMinimized = settings.StartMinimized;
            MinimizeToTrayOnClose = settings.MinimizeToTrayOnClose;

            foreach (CategoryViewModel category in Categories)
            {
                CategorySetting setting = settings.CategoryFor(category.Category);
                category.Load(setting.Volume, setting.Muted);
            }

            ExcludedApps.Clear();
            foreach (string app in settings.ExcludedApps)
            {
                ExcludedApps.Add(app);
            }

            PauseShortcutText = settings.PauseShortcut;
            ShowShortcutStatus(_controller.ShortcutError);
            ShowAudioState(_controller.AudioState);
            OnPropertyChanged(nameof(StartupDisabledByWindows));
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>Lights the tile for a key pressed in the test area. Nothing about the key is stored.</summary>
    public void ShowTestKey(KeyCategory category, bool? capsLockOn)
    {
        KeyTileViewModel? tile = KeyTiles.FirstOrDefault(t => t.Category == category);
        if (tile is null)
        {
            return;
        }

        tile.IsLit = true;
        tile.LitAtMs = MonotonicClock.NowMs;
        if (capsLockOn is bool on)
        {
            CapsLockState = on ? "Caps Lock is on" : "Caps Lock is off";
        }

        _tileTimer.Start();
    }

    /// <summary>Applies a shortcut captured by the shortcut box.</summary>
    public void CaptureShortcut(HotkeyModifiers modifiers, int virtualKey)
    {
        string? error = HotkeyGesture.TryCreate(modifiers, virtualKey, out HotkeyGesture? gesture);
        if (error is not null)
        {
            ShowShortcutStatus(error);
            return;
        }

        ApplyShortcut(gesture!.ToString());
    }

    public void ShowAudioState(AudioOutputState state) =>
        AudioStatus = state == AudioOutputState.NoDevice
            ? "No audio output is available right now. Clickable will start playing as soon as one is connected."
            : "";

    private void ApplyShortcut(string text)
    {
        string? error = _controller.SetPauseShortcut(text);
        PauseShortcutText = _controller.Settings.PauseShortcut;
        ShowShortcutStatus(error);
    }

    private void ShowShortcutStatus(string? error)
    {
        ShortcutHasError = error is not null;
        ShortcutMessage = error
            ?? (_pauseShortcutText.Length == 0
                ? "No shortcut. Use the tray icon or this window to pause."
                : $"Press {_pauseShortcutText} in any app to pause or resume keyboard sounds.");
    }

    private void OnCategoryChanged(CategoryViewModel category)
    {
        if (_loading)
        {
            return;
        }

        _controller.Update(s =>
        {
            CategorySetting setting = s.CategoryFor(category.Category);
            setting.Volume = category.VolumePercent / 100;
            setting.Muted = category.Muted;
        });
    }

    private void OnPreview(CategoryViewModel category) => _controller.Preview(category.Category, category.VolumePercent / 100);

    private void AddExcludedApp()
    {
        string? name = SettingsValidator.NormalizeAppName(NewExcludedApp);
        if (name is null)
        {
            ExcludedAppError = "Enter a program name such as keepass.exe.";
            return;
        }

        ExcludedAppError = "";
        if (!ExcludedApps.Contains(name) && ExcludedApps.Count < AppSettings.MaxExcludedApps)
        {
            ExcludedApps.Add(name);
            _controller.Update(s => s.ExcludedApps = ExcludedApps.ToList());
        }

        NewExcludedApp = "";
    }

    private void RemoveExcludedApp(string? name)
    {
        if (name is not null && ExcludedApps.Remove(name))
        {
            _controller.Update(s => s.ExcludedApps = ExcludedApps.ToList());
        }
    }

    private void FadeTiles()
    {
        long now = MonotonicClock.NowMs;
        bool anyLit = false;
        foreach (KeyTileViewModel tile in KeyTiles)
        {
            if (tile.IsLit && now - tile.LitAtMs > TileLitMs)
            {
                tile.IsLit = false;
            }

            anyLit |= tile.IsLit;
        }

        if (!anyLit)
        {
            _tileTimer.Stop();
        }
    }

    private static void OpenFolder(string path)
    {
        System.IO.Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true })?.Dispose();
    }

    private static string TileLabel(KeyCategory category) => category switch
    {
        KeyCategory.Typing => "A–Z 0–9",
        KeyCategory.CapsLock => "Caps",
        KeyCategory.Windows => "Win",
        KeyCategory.Escape => "Esc",
        KeyCategory.ArrowUp => "↑",
        KeyCategory.ArrowDown => "↓",
        KeyCategory.ArrowLeft => "←",
        KeyCategory.ArrowRight => "→",
        KeyCategory.OtherKeys => "Other",
        _ => category.ToString(),
    };
}
