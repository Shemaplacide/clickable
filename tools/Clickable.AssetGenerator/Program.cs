using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Clickable.AssetGenerator;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;

// Regenerates every bundled asset. Run from the repository root:
//   dotnet run --project tools/Clickable.AssetGenerator
// Output is deterministic: running it twice produces identical files.

string repositoryRoot = args.Length > 0 ? args[0] : Directory.GetCurrentDirectory();
string assetsRoot = Path.Combine(repositoryRoot, "src", "Clickable.App", "Assets");
string soundsRoot = Path.Combine(assetsRoot, "Sounds");
if (!Directory.Exists(Path.Combine(repositoryRoot, "src")))
{
    Console.Error.WriteLine("Run this from the repository root, or pass the root as the first argument.");
    return 1;
}

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
foreach (ProfileDesign profile in SoundDesigns.All)
{
    string directory = Path.Combine(soundsRoot, profile.Id);
    if (Directory.Exists(directory))
    {
        Directory.Delete(directory, recursive: true);
    }

    Directory.CreateDirectory(directory);
    var manifest = new SoundProfileManifest
    {
        Id = profile.Id,
        Name = profile.Name,
        Description = profile.Description,
        GainDb = profile.GainDb,
    };

    foreach ((SoundSlot slot, SlotDesign design) in profile.Slots.OrderBy(pair => pair.Key))
    {
        var files = new List<string>();
        for (int variant = 0; variant < design.Variants.Count; variant++)
        {
            string fileName = design.Variants.Count == 1
                ? $"{ToKebab(slot)}.wav"
                : $"{ToKebab(slot)}-{variant + 1}.wav";
            float[] samples = Synth.Render(design.Variants[variant]);
            var clip = new SoundClip(samples, 1, Synth.SampleRate);

            // Store at a consistent peak; the app re-normalises loudness at load time anyway.
            float peak = LoudnessNormalizer.Peak(clip);
            SoundClip stored = peak > 0 ? clip.WithGain(0.7f / peak) : clip;
            using (FileStream file = File.Create(Path.Combine(directory, fileName)))
            {
                WavFile.Write16BitPcm(file, stored);
            }

            files.Add(fileName);
            Console.WriteLine($"{profile.Id}/{fileName}  {stored.Duration.TotalMilliseconds:0} ms");
        }

        manifest.Sounds[slot.ToString()] = new SlotDefinition { Files = files, GainDb = design.GainDb, Pan = design.Pan };
    }

    File.WriteAllText(Path.Combine(directory, SoundProfileManifest.FileName), JsonSerializer.Serialize(manifest, jsonOptions) + Environment.NewLine);
}

IconRenderer.WriteIcon(Path.Combine(assetsRoot, "Clickable.ico"));
IconRenderer.WritePng(Path.Combine(assetsRoot, "Clickable.png"), 256);
Directory.CreateDirectory(Path.Combine(repositoryRoot, "docs", "images"));
IconRenderer.WritePng(Path.Combine(repositoryRoot, "docs", "images", "clickable-icon.png"), 128);
Console.WriteLine("Icon written.");
return 0;

static string ToKebab(SoundSlot slot)
{
    string name = slot.ToString();
    var builder = new System.Text.StringBuilder();
    for (int i = 0; i < name.Length; i++)
    {
        if (i > 0 && char.IsUpper(name[i]))
        {
            builder.Append('-');
        }

        builder.Append(char.ToLowerInvariant(name[i]));
    }

    return builder.ToString();
}
