using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;

namespace Clickable.Core.Profiles;

/// <summary>Summary of an installed profile, shown in the profile picker.</summary>
public sealed record SoundProfileInfo(string Id, string Name, string Description, string Directory, bool IsBuiltIn);

/// <summary>A profile that has been read from disk and is ready to play.</summary>
public sealed record LoadedProfile(SoundProfileInfo Info, SoundBank Bank, IReadOnlyList<string> Warnings);

/// <summary>Finds sound profiles on disk and loads them into memory.</summary>
/// <remarks>
/// Built-in profiles ship next to the executable. Users can add their own folders under
/// <c>%APPDATA%\Clickable\Profiles</c>. Every file goes through <see cref="WavFile"/> validation, and any
/// slot that cannot be loaded falls back to the built-in default profile, so a broken custom profile
/// degrades gracefully instead of making keys silent.
/// </remarks>
public static partial class SoundProfileLoader
{
    public const string DefaultProfileId = "soft";

    private const int MaxVariantsPerSlot = 8;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>Lists valid profiles. Built-in profiles win when a user profile reuses their id.</summary>
    public static IReadOnlyList<SoundProfileInfo> Discover(string builtInRoot, string? userRoot, ICollection<string>? warnings = null)
    {
        var found = new List<SoundProfileInfo>();
        AddProfiles(builtInRoot, isBuiltIn: true, found, warnings);
        if (userRoot is not null)
        {
            AddProfiles(userRoot, isBuiltIn: false, found, warnings);
        }

        return found;
    }

    /// <summary>Loads every slot of <paramref name="profile"/>, filling gaps from <paramref name="fallback"/>.</summary>
    public static LoadedProfile Load(SoundProfileInfo profile, LoadedProfile? fallback = null)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var warnings = new List<string>();
        SoundProfileManifest manifest = ReadManifest(Path.Combine(profile.Directory, SoundProfileManifest.FileName));
        float profileGain = SoundBank.DecibelsToGain(Math.Clamp(manifest.GainDb, -24, 6));

        var slots = new Dictionary<SoundSlot, SlotSounds>();
        foreach (SoundSlot slot in Enum.GetValues<SoundSlot>())
        {
            SlotSounds? sounds = TryLoadSlot(profile, manifest, slot, profileGain, warnings);
            if (sounds is null && fallback is not null && fallback.Bank.HasSlot(slot))
            {
                sounds = fallback.Bank.GetSlotForFallback(slot);
                warnings.Add($"{slot}: using the sound from the {fallback.Info.Name} profile.");
            }

            if (sounds is not null)
            {
                slots[slot] = sounds;
            }
        }

        // A slot with nothing at all borrows the typing sound so that every key still gives feedback.
        if (slots.TryGetValue(SoundSlot.Typing, out SlotSounds? typing))
        {
            foreach (SoundSlot slot in Enum.GetValues<SoundSlot>())
            {
                slots.TryAdd(slot, typing);
            }
        }

        return new LoadedProfile(profile, new SoundBank(slots), warnings);
    }

    internal static bool IsValidProfileId(string id) => ProfileIdPattern().IsMatch(id);

    private static void AddProfiles(string root, bool isBuiltIn, List<SoundProfileInfo> found, ICollection<string>? warnings)
    {
        if (!Directory.Exists(root))
        {
            return;
        }

        foreach (string directory in Directory.EnumerateDirectories(root).Order(StringComparer.OrdinalIgnoreCase))
        {
            string manifestPath = Path.Combine(directory, SoundProfileManifest.FileName);
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            try
            {
                SoundProfileManifest manifest = ReadManifest(manifestPath);
                if (found.Any(p => p.Id.Equals(manifest.Id, StringComparison.OrdinalIgnoreCase)))
                {
                    warnings?.Add($"Profile '{manifest.Id}' in {Path.GetFileName(directory)} was skipped because that id is already used.");
                    continue;
                }

                found.Add(new SoundProfileInfo(manifest.Id, manifest.Name, manifest.Description, directory, isBuiltIn));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                warnings?.Add($"Profile folder {Path.GetFileName(directory)} was skipped: {ex.Message}");
            }
        }
    }

    private static SoundProfileManifest ReadManifest(string path)
    {
        var info = new FileInfo(path);
        if (info.Length > 64 * 1024)
        {
            throw new InvalidDataException("profile.json is too large.");
        }

        SoundProfileManifest manifest = JsonSerializer.Deserialize<SoundProfileManifest>(File.ReadAllText(path), JsonOptions)
            ?? throw new InvalidDataException("profile.json is empty.");

        if (manifest.SchemaVersion > SoundProfileManifest.CurrentSchemaVersion)
        {
            throw new InvalidDataException($"profile.json uses a newer format (version {manifest.SchemaVersion}).");
        }

        if (!IsValidProfileId(manifest.Id))
        {
            throw new InvalidDataException("profile.json needs an 'id' of lowercase letters, digits and dashes.");
        }

        if (string.IsNullOrWhiteSpace(manifest.Name))
        {
            manifest.Name = manifest.Id;
        }

        manifest.Name = Truncate(manifest.Name.Trim(), 40);
        manifest.Description = Truncate(manifest.Description.Trim(), 200);
        return manifest;
    }

    private static SlotSounds? TryLoadSlot(SoundProfileInfo profile, SoundProfileManifest manifest, SoundSlot slot, float profileGain, List<string> warnings)
    {
        SlotDefinition? definition = manifest.Sounds
            .FirstOrDefault(pair => pair.Key.Equals(slot.ToString(), StringComparison.OrdinalIgnoreCase)).Value;
        if (definition is null || definition.Files.Count == 0)
        {
            return null;
        }

        var variants = new List<SoundClip>();
        foreach (string fileName in definition.Files.Take(MaxVariantsPerSlot))
        {
            // Only plain file names are allowed: a profile must not read files outside its own folder.
            if (!IsPlainFileName(fileName))
            {
                warnings.Add($"{slot}: '{fileName}' is not a plain file name and was ignored.");
                continue;
            }

            try
            {
                variants.Add(LoudnessNormalizer.Normalize(WavFile.Read(Path.Combine(profile.Directory, fileName))));
            }
            catch (Exception ex) when (ex is InvalidSoundFileException or IOException or UnauthorizedAccessException)
            {
                warnings.Add($"{slot}: {ex.Message}");
            }
        }

        if (variants.Count == 0)
        {
            return null;
        }

        float gain = profileGain * SoundBank.DecibelsToGain(Math.Clamp(definition.GainDb, -24, 6));
        return new SlotSounds(variants, gain, (float)Math.Clamp(definition.Pan, -1, 1));
    }

    private static bool IsPlainFileName(string fileName) =>
        !string.IsNullOrWhiteSpace(fileName)
        && fileName.IndexOfAny(['/', '\\', ':']) < 0
        && !fileName.Contains("..", StringComparison.Ordinal)
        && fileName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

    private static string Truncate(string value, int maxLength) => value.Length <= maxLength ? value : value[..maxLength];

    [GeneratedRegex("^[a-z0-9][a-z0-9-]{0,39}$")]
    private static partial Regex ProfileIdPattern();
}
