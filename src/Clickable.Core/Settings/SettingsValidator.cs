using System;
using System.Buffers;
using System.Collections.Generic;
using System.Linq;
using Clickable.Core.Keyboard;
using Clickable.Core.Shortcuts;

namespace Clickable.Core.Settings;

/// <summary>
/// Repairs settings that were edited by hand, written by another version, or partly corrupted, so that
/// the rest of the app can trust every value.
/// </summary>
public static class SettingsValidator
{
    // Path.GetInvalidFileNameChars() depends on the OS running the code; Windows rules apply to these names.
    private static readonly SearchValues<char> WindowsInvalidFileNameChars = SearchValues.Create("<>:\"/\\|?*");

    /// <summary>Returns <paramref name="settings"/> with every value clamped or replaced by a safe default.</summary>
    public static AppSettings Normalize(AppSettings? settings)
    {
        settings ??= new AppSettings();

        settings.MasterVolume = ClampVolume(settings.MasterVolume, AppSettings.DefaultMasterVolume);
        settings.ProfileId = string.IsNullOrWhiteSpace(settings.ProfileId) ? "soft" : settings.ProfileId.Trim().ToLowerInvariant();
        settings.Theme = Enum.IsDefined(settings.Theme) ? settings.Theme : ThemePreference.System;
        settings.PlayOn = Enum.IsDefined(settings.PlayOn) ? settings.PlayOn : PlayOnMode.KeyDown;
        settings.Repeat = Enum.IsDefined(settings.Repeat) ? settings.Repeat : RepeatMode.Throttled;

        var stored = new Dictionary<string, CategorySetting>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, CategorySetting> pair in settings.Categories ?? new Dictionary<string, CategorySetting>())
        {
            if (pair.Value is not null)
            {
                stored[pair.Key] = pair.Value;
            }
        }

        var categories = new Dictionary<string, CategorySetting>();
        foreach (KeyCategory category in Enum.GetValues<KeyCategory>())
        {
            CategorySetting? existing = stored.GetValueOrDefault(category.ToString());
            categories[category.ToString()] = new CategorySetting
            {
                Volume = ClampVolume(existing?.Volume ?? double.NaN, AppSettings.DefaultVolumeFor(category)),
                Muted = existing?.Muted ?? false,
            };
        }

        settings.Categories = categories;

        if (settings.PauseShortcut is null
            || (settings.PauseShortcut.Length > 0 && HotkeyGesture.TryParse(settings.PauseShortcut, out _) is not null))
        {
            settings.PauseShortcut = AppSettings.DefaultPauseShortcut;
        }

        settings.ExcludedApps = NormalizeExcludedApps(settings.ExcludedApps);
        settings.SchemaVersion = AppSettings.CurrentSchemaVersion;
        return settings;
    }

    /// <summary>
    /// Turns user input such as "C:\Program Files\KeePass\KeePass.exe" or "notepad" into a lowercase file name.
    /// Returns null when the entry cannot be an executable name.
    /// </summary>
    public static string? NormalizeAppName(string? entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
        {
            return null;
        }

        string name = entry.Trim().Trim('"');
        int lastSeparator = name.LastIndexOfAny(['\\', '/']);
        if (lastSeparator >= 0)
        {
            name = name[(lastSeparator + 1)..];
        }

        name = name.ToLowerInvariant();
        if (!name.EndsWith(".exe", StringComparison.Ordinal))
        {
            name += ".exe";
        }

        bool valid = name.Length is > 4 and <= 128 && name.AsSpan().IndexOfAny(WindowsInvalidFileNameChars) < 0 && !name.Any(char.IsControl);
        return valid ? name : null;
    }

    private static List<string> NormalizeExcludedApps(List<string>? apps) =>
        (apps ?? new List<string>())
            .Select(NormalizeAppName)
            .OfType<string>()
            .Distinct(StringComparer.Ordinal)
            .Take(AppSettings.MaxExcludedApps)
            .ToList();

    private static double ClampVolume(double value, double fallback) =>
        double.IsFinite(value) ? Math.Clamp(value, 0, 1) : fallback;
}
