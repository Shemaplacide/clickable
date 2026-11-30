using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;

namespace Clickable.Core.Tests.Profiles;

/// <summary>Checks the sound files that actually ship with the app.</summary>
public class BundledProfilesTests
{
    private static readonly string SoundsRoot = Path.Combine(FindRepositoryRoot(), "src", "Clickable.App", "Assets", "Sounds");

    [Fact]
    public void Seven_built_in_profiles_are_present()
    {
        IReadOnlyList<SoundProfileInfo> profiles = SoundProfileLoader.Discover(SoundsRoot, null);
        Assert.Equal(new[] { "bubble", "mechanical", "minimal", "retro", "soft", "typewriter", "wood" }, profiles.Select(p => p.Id).Order());
    }

    [Theory]
    [InlineData("soft")]
    [InlineData("mechanical")]
    [InlineData("minimal")]
    [InlineData("typewriter")]
    [InlineData("bubble")]
    [InlineData("wood")]
    [InlineData("retro")]
    public void Profile_defines_every_slot_with_valid_short_files(string id)
    {
        SoundProfileInfo info = SoundProfileLoader.Discover(SoundsRoot, null).Single(p => p.Id == id);
        LoadedProfile loaded = SoundProfileLoader.Load(info);

        Assert.Empty(loaded.Warnings);
        foreach (SoundSlot slot in Enum.GetValues<SoundSlot>())
        {
            Assert.True(loaded.Bank.TrySelect(slot, out SelectedSound sound), $"{id} is missing {slot}");
            Assert.True(sound.Clip.Duration <= TimeSpan.FromMilliseconds(200), $"{id}/{slot} rings too long");
            Assert.True(LoudnessNormalizer.Peak(sound.Clip) <= LoudnessNormalizer.PeakCeiling + 1e-4f);
        }
    }

    [Fact]
    public void Ordinary_keys_have_several_variants()
    {
        foreach (SoundProfileInfo info in SoundProfileLoader.Discover(SoundsRoot, null))
        {
            LoadedProfile loaded = SoundProfileLoader.Load(info);
            var distinct = new HashSet<SoundClip>();
            for (int i = 0; i < 40; i++)
            {
                loaded.Bank.TrySelect(SoundSlot.Typing, out SelectedSound sound);
                distinct.Add(sound.Clip);
            }

            Assert.True(distinct.Count >= 3, info.Id);
        }
    }

    [Fact]
    public void Profiles_sound_genuinely_different()
    {
        // Compare the typing sound's length and brightness (zero-crossing rate) across profiles.
        var fingerprints = SoundProfileLoader.Discover(SoundsRoot, null)
            .Select(info => SoundProfileLoader.Load(info))
            .Select(loaded =>
            {
                loaded.Bank.TrySelect(SoundSlot.Typing, out SelectedSound sound);
                return (Length: sound.Clip.Duration.TotalMilliseconds, Brightness: ZeroCrossingRate(sound.Clip));
            })
            .ToList();

        for (int a = 0; a < fingerprints.Count; a++)
        {
            for (int b = a + 1; b < fingerprints.Count; b++)
            {
                bool lengthDiffers = Math.Abs(fingerprints[a].Length - fingerprints[b].Length) >= 10;
                bool brightnessDiffers = Math.Abs(fingerprints[a].Brightness - fingerprints[b].Brightness) > 0.25 * Math.Max(fingerprints[a].Brightness, fingerprints[b].Brightness);
                Assert.True(lengthDiffers || brightnessDiffers);
            }
        }
    }

    [Fact]
    public void Left_and_right_arrows_are_panned_apart()
    {
        foreach (SoundProfileInfo info in SoundProfileLoader.Discover(SoundsRoot, null))
        {
            LoadedProfile loaded = SoundProfileLoader.Load(info);
            loaded.Bank.TrySelect(SoundSlot.ArrowLeft, out SelectedSound left);
            loaded.Bank.TrySelect(SoundSlot.ArrowRight, out SelectedSound right);
            Assert.True(left.Pan < 0 && right.Pan > 0, info.Id);
        }
    }

    private static double ZeroCrossingRate(SoundClip clip)
    {
        int crossings = 0;
        for (int i = 1; i < clip.Samples.Length; i++)
        {
            if ((clip.Samples[i - 1] < 0) != (clip.Samples[i] < 0))
            {
                crossings++;
            }
        }

        return (double)crossings / clip.Samples.Length;
    }

    private static string FindRepositoryRoot()
    {
        string? directory = AppContext.BaseDirectory;
        while (directory is not null && !File.Exists(Path.Combine(directory, "Clickable.slnx")))
        {
            directory = Path.GetDirectoryName(directory);
        }

        return directory ?? throw new InvalidOperationException("Repository root not found.");
    }
}
