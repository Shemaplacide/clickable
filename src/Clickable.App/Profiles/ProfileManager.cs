using System;
using System.Collections.Generic;
using System.Linq;
using Clickable.App.Platform;
using Clickable.Core.Profiles;

namespace Clickable.App.Profiles;

/// <summary>
/// Knows which sound profiles are installed and keeps the active one loaded in memory. The default
/// (Soft) profile is always loaded too, as the fallback for missing or broken sounds in other profiles.
/// </summary>
internal sealed class ProfileManager
{
    private readonly Dictionary<string, LoadedProfile> _loaded = new(StringComparer.Ordinal);
    private LoadedProfile? _fallback;

    public IReadOnlyList<SoundProfileInfo> Profiles { get; private set; } = Array.Empty<SoundProfileInfo>();

    /// <summary>Rescans built-in and user profile folders.</summary>
    public void Refresh()
    {
        var warnings = new List<string>();
        Profiles = SoundProfileLoader.Discover(AppPaths.BuiltInProfilesDirectory, AppPaths.UserProfilesDirectory, warnings);
        foreach (string warning in warnings)
        {
            DiagnosticLog.Warn(warning);
        }

        if (Profiles.Count == 0)
        {
            DiagnosticLog.Error($"No sound profiles found in {AppPaths.BuiltInProfilesDirectory}.");
        }
    }

    /// <summary>Returns the profile with <paramref name="id"/>, or the default if it is not installed.</summary>
    public LoadedProfile? Load(string id)
    {
        SoundProfileInfo? info = Profiles.FirstOrDefault(p => p.Id == id)
            ?? Profiles.FirstOrDefault(p => p.Id == SoundProfileLoader.DefaultProfileId)
            ?? (Profiles.Count > 0 ? Profiles[0] : null);
        if (info is null)
        {
            return null;
        }

        if (_loaded.TryGetValue(info.Id, out LoadedProfile? cached))
        {
            return cached;
        }

        _fallback ??= LoadFallback();
        LoadedProfile loaded = SoundProfileLoader.Load(info, info.Id == SoundProfileLoader.DefaultProfileId ? null : _fallback);
        foreach (string warning in loaded.Warnings)
        {
            DiagnosticLog.Warn($"Profile {info.Id}: {warning}");
        }

        // Keep only the default and the active profile in memory.
        foreach (string key in _loaded.Keys.Where(k => k != SoundProfileLoader.DefaultProfileId).ToList())
        {
            _loaded.Remove(key);
        }

        _loaded[info.Id] = loaded;
        return loaded;
    }

    private LoadedProfile? LoadFallback()
    {
        SoundProfileInfo? info = Profiles.FirstOrDefault(p => p.Id == SoundProfileLoader.DefaultProfileId && p.IsBuiltIn);
        if (info is null)
        {
            return null;
        }

        LoadedProfile fallback = SoundProfileLoader.Load(info);
        _loaded[info.Id] = fallback;
        return fallback;
    }
}
