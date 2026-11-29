using System.Collections.Generic;
using Clickable.Core.Keyboard;

namespace Clickable.Core.Settings;

/// <summary>Light, dark, or follow the Windows app theme.</summary>
public enum ThemePreference
{
    System,
    Light,
    Dark,
}

/// <summary>Volume and mute for one key category, as stored on disk.</summary>
public sealed class CategorySetting
{
    public double Volume { get; set; } = 1.0;

    public bool Muted { get; set; }
}

/// <summary>
/// Everything the user can configure. Serialised to <c>%APPDATA%\Clickable\settings.json</c>.
/// </summary>
/// <remarks>
/// <para>Contains preferences only: never typed text, key history, or window titles.</para>
/// <para>When adding a property, give it a safe default here and validate it in <see cref="SettingsValidator"/>.
/// Increase <see cref="CurrentSchemaVersion"/> only when an existing property changes meaning, and add a
/// migration step in <see cref="SettingsStore"/>.</para>
/// </remarks>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;
    public const double DefaultMasterVolume = 0.35;
    public const string DefaultPauseShortcut = "Ctrl+Alt+Shift+K";
    public const int MaxExcludedApps = 50;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public bool SoundsEnabled { get; set; } = true;

    /// <summary>0–1. Applied inside Clickable only; the Windows volume is never changed.</summary>
    public double MasterVolume { get; set; } = DefaultMasterVolume;

    public string ProfileId { get; set; } = "soft";

    public ThemePreference Theme { get; set; } = ThemePreference.System;

    /// <summary>
    /// Per-category volume and mute, keyed by <see cref="KeyCategory"/> name. Stored with string keys so that a
    /// file containing a category from a newer version still loads (unknown names are dropped on validation).
    /// </summary>
    public Dictionary<string, CategorySetting> Categories { get; set; } = CreateDefaultCategories();

    public PlayOnMode PlayOn { get; set; } = PlayOnMode.KeyDown;

    public RepeatMode Repeat { get; set; } = RepeatMode.Throttled;

    /// <summary>Off by default so remapping tools and macros do not cause double sounds.</summary>
    public bool PlayInjectedKeys { get; set; }

    public bool StartWithWindows { get; set; }

    /// <summary>When Clickable starts with Windows, stay in the notification area instead of opening the window.</summary>
    public bool StartMinimized { get; set; } = true;

    public bool MinimizeToTrayOnClose { get; set; } = true;

    public bool HasSeenTrayExplanation { get; set; }

    /// <summary>Global pause/resume shortcut, e.g. "Ctrl+Alt+Shift+K". Empty disables it.</summary>
    public string PauseShortcut { get; set; } = DefaultPauseShortcut;

    /// <summary>Executable names (e.g. "keepass.exe") in which Clickable stays silent.</summary>
    public List<string> ExcludedApps { get; set; } = new();

    /// <summary>Default level for each category: modifiers and navigation sit well below typing.</summary>
    public static double DefaultVolumeFor(KeyCategory category) => category switch
    {
        KeyCategory.Typing => 1.0,
        KeyCategory.Enter => 0.9,
        KeyCategory.Space => 0.85,
        KeyCategory.Backspace => 0.85,
        KeyCategory.Delete => 0.8,
        KeyCategory.Tab => 0.7,
        KeyCategory.Escape => 0.7,
        KeyCategory.CapsLock => 0.75,
        KeyCategory.Shift => 0.45,
        KeyCategory.Ctrl or KeyCategory.Alt or KeyCategory.Windows => 0.4,
        KeyCategory.ArrowUp or KeyCategory.ArrowDown or KeyCategory.ArrowLeft or KeyCategory.ArrowRight => 0.65,
        KeyCategory.OtherKeys => 0.6,
        _ => 1.0,
    };

    public static Dictionary<string, CategorySetting> CreateDefaultCategories()
    {
        var categories = new Dictionary<string, CategorySetting>();
        foreach (KeyCategory category in System.Enum.GetValues<KeyCategory>())
        {
            categories[category.ToString()] = new CategorySetting { Volume = DefaultVolumeFor(category) };
        }

        return categories;
    }

    /// <summary>The stored setting for <paramref name="category"/>; validated settings always contain every category.</summary>
    public CategorySetting CategoryFor(KeyCategory category)
    {
        string key = category.ToString();
        if (!Categories.TryGetValue(key, out CategorySetting? setting))
        {
            setting = new CategorySetting { Volume = DefaultVolumeFor(category) };
            Categories[key] = setting;
        }

        return setting;
    }

    /// <summary>Builds the immutable snapshot the keyboard router uses.</summary>
    public RoutingOptions ToRoutingOptions()
    {
        var levels = new Dictionary<KeyCategory, CategoryLevel>();
        foreach (KeyCategory category in System.Enum.GetValues<KeyCategory>())
        {
            CategorySetting setting = CategoryFor(category);
            levels[category] = new CategoryLevel(setting.Volume, setting.Muted);
        }

        return new RoutingOptions(SoundsEnabled, PlayOn, Repeat, PlayInjectedKeys, levels);
    }
}
