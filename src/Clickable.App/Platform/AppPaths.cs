using System;
using System.IO;

namespace Clickable.App.Platform;

/// <summary>Where Clickable keeps its files. All locations are per user; nothing needs administrator rights.</summary>
internal static class AppPaths
{
    /// <summary>%APPDATA%\Clickable — settings and user sound profiles (roams with the Windows profile).</summary>
    public static string SettingsDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Clickable");

    /// <summary>%APPDATA%\Clickable\Profiles — optional custom sound profiles.</summary>
    public static string UserProfilesDirectory { get; } = Path.Combine(SettingsDirectory, "Profiles");

    /// <summary>%LOCALAPPDATA%\Clickable\logs — local diagnostics, never uploaded.</summary>
    public static string LogDirectory { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Clickable", "logs");

    /// <summary>Built-in sound profiles installed next to Clickable.exe.</summary>
    public static string BuiltInProfilesDirectory { get; } = Path.Combine(AppContext.BaseDirectory, "Assets", "Sounds");

    /// <summary>Full path of the running executable (used for the "Start with Windows" entry).</summary>
    public static string ExecutablePath { get; } = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Clickable.exe");
}
