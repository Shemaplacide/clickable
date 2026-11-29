using System;
using System.Collections.Generic;
using System.IO;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;
using Clickable.Core.Profiles;
using Clickable.Core.Tests.Audio;

namespace Clickable.Core.Tests.Profiles;

public sealed class SoundProfileLoaderTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "clickable-tests-" + Guid.NewGuid().ToString("N"));

    public SoundProfileLoaderTests()
    {
        Directory.CreateDirectory(_root);
    }

    public void Dispose()
    {
        Directory.Delete(_root, recursive: true);
    }

    private string CreateProfile(string folder, string json, params string[] wavFiles)
    {
        string dir = Path.Combine(_root, folder);
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "profile.json"), json);
        foreach (string file in wavFiles)
        {
            File.WriteAllBytes(Path.Combine(dir, file), TestClips.ToWav(TestClips.Sine(800, 0.03, 0.4f)));
        }

        return dir;
    }

    [Fact]
    public void Discovers_and_loads_a_valid_profile()
    {
        CreateProfile("soft", """
            { "id": "soft", "name": "Soft", "description": "Gentle",
              "sounds": { "Typing": { "files": ["a.wav", "b.wav"] }, "Enter": { "files": ["enter.wav"] } } }
            """, "a.wav", "b.wav", "enter.wav");

        IReadOnlyList<SoundProfileInfo> profiles = SoundProfileLoader.Discover(_root, null);
        SoundProfileInfo info = Assert.Single(profiles);
        Assert.Equal("Soft", info.Name);

        LoadedProfile loaded = SoundProfileLoader.Load(info);
        Assert.Empty(loaded.Warnings);
        Assert.True(loaded.Bank.TrySelect(SoundSlot.Enter, out _));

        // Slots the profile does not define borrow the typing sound.
        Assert.True(loaded.Bank.TrySelect(SoundSlot.ArrowLeft, out _));
    }

    [Fact]
    public void Missing_and_invalid_files_fall_back_to_the_default_profile()
    {
        string builtIn = Path.Combine(_root, "builtin");
        Directory.CreateDirectory(builtIn);
        string softDir = Path.Combine(builtIn, "soft");
        Directory.CreateDirectory(softDir);
        File.WriteAllText(Path.Combine(softDir, "profile.json"), """{ "id": "soft", "sounds": { "Typing": { "files": ["k.wav"] }, "Enter": { "files": ["k.wav"] } } }""");
        File.WriteAllBytes(Path.Combine(softDir, "k.wav"), TestClips.ToWav(TestClips.Sine(500, 0.03, 0.4f)));
        LoadedProfile fallback = SoundProfileLoader.Load(SoundProfileLoader.Discover(builtIn, null)[0]);

        string custom = CreateProfile("custom", """
            { "id": "custom", "sounds": {
                "Typing": { "files": ["ok.wav"] },
                "Enter": { "files": ["missing.wav", "..\\..\\escape.wav"] } } }
            """, "ok.wav");
        var info = new SoundProfileInfo("custom", "custom", "", custom, false);

        LoadedProfile loaded = SoundProfileLoader.Load(info, fallback);

        Assert.Contains(loaded.Warnings, w => w.Contains("not a plain file name", StringComparison.Ordinal));
        Assert.Contains(loaded.Warnings, w => w.Contains("File not found", StringComparison.Ordinal));
        Assert.True(loaded.Bank.TrySelect(SoundSlot.Enter, out _));
    }

    [Fact]
    public void Invalid_manifests_are_skipped_with_a_warning()
    {
        CreateProfile("bad-json", "{ not json");
        CreateProfile("bad-id", """{ "id": "Has Spaces!" }""");
        CreateProfile("newer", """{ "schemaVersion": 99, "id": "newer" }""");

        var warnings = new List<string>();
        Assert.Empty(SoundProfileLoader.Discover(_root, null, warnings));
        Assert.Equal(3, warnings.Count);
    }

    [Fact]
    public void User_profile_cannot_replace_a_built_in_id()
    {
        string builtIn = Path.Combine(_root, "builtin");
        string user = Path.Combine(_root, "user");
        Directory.CreateDirectory(Path.Combine(builtIn, "soft"));
        Directory.CreateDirectory(Path.Combine(user, "soft"));
        File.WriteAllText(Path.Combine(builtIn, "soft", "profile.json"), """{ "id": "soft", "name": "Soft" }""");
        File.WriteAllText(Path.Combine(user, "soft", "profile.json"), """{ "id": "soft", "name": "Imposter" }""");

        var warnings = new List<string>();
        IReadOnlyList<SoundProfileInfo> profiles = SoundProfileLoader.Discover(builtIn, user, warnings);

        Assert.Equal("Soft", Assert.Single(profiles).Name);
        Assert.Single(warnings);
    }

    [Fact]
    public void Typing_variants_vary_but_never_repeat_back_to_back()
    {
        var clips = new List<SoundClip> { TestClips.Constant(0.1f, 10), TestClips.Constant(0.2f, 10), TestClips.Constant(0.3f, 10) };
        var bank = new SoundBank(new Dictionary<SoundSlot, SlotSounds> { [SoundSlot.Typing] = new(clips, 1f, 0f) }, randomSeed: 42);

        SoundClip? previous = null;
        var pitches = new HashSet<float>();
        for (int i = 0; i < 50; i++)
        {
            Assert.True(bank.TrySelect(SoundSlot.Typing, out SelectedSound sound));
            Assert.NotSame(previous, sound.Clip);
            Assert.InRange(sound.Pitch, 1 - SoundBank.TypingPitchJitter, 1 + SoundBank.TypingPitchJitter);
            previous = sound.Clip;
            pitches.Add(sound.Pitch);
        }

        Assert.True(pitches.Count > 10);
    }
}
