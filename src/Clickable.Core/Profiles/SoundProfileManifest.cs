using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Clickable.Core.Profiles;

/// <summary>
/// The <c>profile.json</c> file inside a sound-profile folder. See README "Adding a sound profile".
/// </summary>
public sealed class SoundProfileManifest
{
    public const string FileName = "profile.json";
    public const int CurrentSchemaVersion = 1;

    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Stable identifier stored in settings, e.g. "soft". Lowercase letters, digits and dashes.</summary>
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("name")]
    public string Name { get; set; } = "";

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    /// <summary>Overall level offset for the profile in decibels (e.g. -3 for a quieter profile).</summary>
    [JsonPropertyName("gainDb")]
    public double GainDb { get; set; }

    /// <summary>Sounds keyed by <see cref="Keyboard.SoundSlot"/> name.</summary>
    [JsonPropertyName("sounds")]
    public Dictionary<string, SlotDefinition> Sounds { get; set; } = new();
}

/// <summary>One slot in a profile: one or more WAV variants plus optional level and stereo position.</summary>
public sealed class SlotDefinition
{
    /// <summary>WAV file names in the profile folder. Several files give natural variation.</summary>
    [JsonPropertyName("files")]
    public List<string> Files { get; set; } = new();

    [JsonPropertyName("gainDb")]
    public double GainDb { get; set; }

    /// <summary>-1 (left) to +1 (right). Used to make Left/Right arrows easier to tell apart.</summary>
    [JsonPropertyName("pan")]
    public double Pan { get; set; }
}
