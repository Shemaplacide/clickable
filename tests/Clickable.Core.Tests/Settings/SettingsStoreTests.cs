using System;
using System.IO;
using Clickable.Core.Keyboard;
using Clickable.Core.Settings;

namespace Clickable.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "clickable-settings-" + Guid.NewGuid().ToString("N"));
    private readonly SettingsStore _store;

    public SettingsStoreTests()
    {
        _store = new SettingsStore(_dir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void First_run_returns_quiet_defaults()
    {
        SettingsLoadResult result = _store.Load();
        Assert.Equal(SettingsLoadStatus.FirstRun, result.Status);
        Assert.Equal(AppSettings.DefaultMasterVolume, result.Settings.MasterVolume);
        Assert.False(result.Settings.StartWithWindows);
        Assert.True(result.Settings.MinimizeToTrayOnClose);
        Assert.Equal(Enum.GetValues<KeyCategory>().Length, result.Settings.Categories.Count);
    }

    [Fact]
    public void Saved_settings_round_trip()
    {
        AppSettings settings = SettingsValidator.Normalize(new AppSettings());
        settings.MasterVolume = 0.7;
        settings.ProfileId = "mechanical";
        settings.Theme = ThemePreference.Dark;
        settings.CategoryFor(KeyCategory.Ctrl).Muted = true;
        settings.ExcludedApps.Add("keepass.exe");
        _store.Save(settings);

        SettingsLoadResult result = _store.Load();
        Assert.Equal(SettingsLoadStatus.Loaded, result.Status);
        Assert.Equal(0.7, result.Settings.MasterVolume);
        Assert.Equal("mechanical", result.Settings.ProfileId);
        Assert.Equal(ThemePreference.Dark, result.Settings.Theme);
        Assert.True(result.Settings.CategoryFor(KeyCategory.Ctrl).Muted);
        Assert.Equal(new[] { "keepass.exe" }, result.Settings.ExcludedApps);
    }

    [Fact]
    public void Saved_file_uses_readable_names()
    {
        _store.Save(SettingsValidator.Normalize(new AppSettings()));
        string json = File.ReadAllText(_store.FilePath);
        Assert.Contains("\"schemaVersion\": 1", json, StringComparison.Ordinal);
        Assert.Contains("\"Typing\"", json, StringComparison.Ordinal);
        Assert.Contains("\"repeat\": \"Throttled\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Corrupt_file_recovers_from_backup_and_is_preserved()
    {
        AppSettings first = SettingsValidator.Normalize(new AppSettings());
        first.MasterVolume = 0.2;
        _store.Save(first);
        first.MasterVolume = 0.3;
        _store.Save(first); // previous file becomes settings.json.bak

        File.WriteAllText(_store.FilePath, "{ this is not json");

        SettingsLoadResult result = _store.Load();
        Assert.Equal(SettingsLoadStatus.RecoveredFromBackup, result.Status);
        Assert.Equal(0.2, result.Settings.MasterVolume);
        Assert.NotNull(result.PreservedCorruptFile);
        Assert.True(File.Exists(result.PreservedCorruptFile));
    }

    [Fact]
    public void Corrupt_file_without_backup_resets_to_defaults()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllBytes(_store.FilePath, new byte[] { 0xFF, 0x00, 0x13, 0x37 });

        SettingsLoadResult result = _store.Load();
        Assert.Equal(SettingsLoadStatus.ResetToDefaults, result.Status);
        Assert.Equal(AppSettings.DefaultMasterVolume, result.Settings.MasterVolume);
    }

    [Fact]
    public void Out_of_range_and_unknown_values_are_repaired()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(_store.FilePath, """
            {
              "schemaVersion": 1,
              "masterVolume": 7,
              "theme": "Purple",
              "repeat": "Sometimes",
              "pauseShortcut": "K",
              "categories": { "Typing": { "volume": -3 }, "FutureCategory": { "volume": 0.5 } },
              "excludedApps": [ "C:\\Tools\\KeePass.exe", "notepad", "", "bad|name" ],
              "someFutureSetting": true
            }
            """);

        AppSettings settings = _store.Load().Settings;
        Assert.Equal(1.0, settings.MasterVolume);
        Assert.Equal(ThemePreference.System, settings.Theme);
        Assert.Equal(RepeatMode.Throttled, settings.Repeat);
        Assert.Equal(AppSettings.DefaultPauseShortcut, settings.PauseShortcut);
        Assert.Equal(0.0, settings.CategoryFor(KeyCategory.Typing).Volume);
        Assert.False(settings.Categories.ContainsKey("FutureCategory"));
        Assert.Equal(new[] { "keepass.exe", "notepad.exe" }, settings.ExcludedApps);
    }

    [Fact]
    public void Empty_shortcut_is_kept_to_allow_disabling_it()
    {
        AppSettings settings = SettingsValidator.Normalize(new AppSettings { PauseShortcut = "" });
        Assert.Equal("", settings.PauseShortcut);
    }

    [Fact]
    public void File_from_newer_version_is_backed_up_before_overwrite()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(_store.FilePath, """{ "schemaVersion": 2, "masterVolume": 0.5 }""");

        AppSettings settings = _store.Load().Settings;
        Assert.Equal(0.5, settings.MasterVolume);
        _store.Save(settings);

        Assert.True(File.Exists(Path.Combine(_dir, "settings.v2.json")));
    }

    [Fact]
    public void Save_leaves_no_temporary_file()
    {
        _store.Save(SettingsValidator.Normalize(new AppSettings()));
        _store.Save(SettingsValidator.Normalize(new AppSettings()));
        Assert.False(File.Exists(_store.FilePath + ".tmp"));
    }

    [Fact]
    public void Routing_options_reflect_settings()
    {
        AppSettings settings = SettingsValidator.Normalize(new AppSettings { SoundsEnabled = false });
        settings.CategoryFor(KeyCategory.Shift).Volume = 0.1;
        RoutingOptions options = settings.ToRoutingOptions();
        Assert.False(options.SoundsEnabled);
        Assert.Equal(0.1, options.LevelOf(KeyCategory.Shift).Volume);
    }
}
