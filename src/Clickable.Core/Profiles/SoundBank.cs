using System;
using System.Collections.Generic;
using Clickable.Core.Audio;
using Clickable.Core.Keyboard;

namespace Clickable.Core.Profiles;

/// <summary>A sound chosen for one key press, ready for the mixer.</summary>
public readonly record struct SelectedSound(SoundClip Clip, float Gain, float Pitch, float Pan);

/// <summary>
/// The preloaded, normalised clips of one profile, plus the variation logic that keeps fast typing from
/// sounding mechanical (in the bad sense).
/// </summary>
/// <remarks>Thread-safe: selection takes a short lock (keyboard dispatch and UI previews may overlap).</remarks>
public sealed class SoundBank
{
    /// <summary>Ordinary keys vary by up to ±2.5% in pitch and ±1 dB in level.</summary>
    internal const float TypingPitchJitter = 0.025f;
    internal const float TypingGainJitterDb = 1f;

    private readonly Dictionary<SoundSlot, SlotSounds> _slots;
    private readonly Random _random;
    private readonly object _gate = new();

    public SoundBank(IReadOnlyDictionary<SoundSlot, SlotSounds> slots, int? randomSeed = null)
    {
        ArgumentNullException.ThrowIfNull(slots);
        _slots = new Dictionary<SoundSlot, SlotSounds>(slots);
        _random = randomSeed is int seed ? new Random(seed) : new Random();
    }

    public bool HasSlot(SoundSlot slot) => _slots.ContainsKey(slot);

    /// <summary>Picks a variant for <paramref name="slot"/>, avoiding the same variant twice in a row.</summary>
    public bool TrySelect(SoundSlot slot, out SelectedSound sound)
    {
        sound = default;
        if (!_slots.TryGetValue(slot, out SlotSounds? sounds) || sounds.Variants.Count == 0)
        {
            return false;
        }

        lock (_gate)
        {
            int index = 0;
            if (sounds.Variants.Count > 1)
            {
                index = _random.Next(sounds.Variants.Count - 1);
                if (index >= sounds.LastVariant)
                {
                    index++; // Skip the previous variant.
                }
            }

            sounds.LastVariant = index;
            float pitch = 1f;
            float gain = sounds.Gain;
            if (slot == SoundSlot.Typing)
            {
                pitch += ((float)_random.NextDouble() * 2f - 1f) * TypingPitchJitter;
                float jitterDb = ((float)_random.NextDouble() * 2f - 1f) * TypingGainJitterDb;
                gain *= DecibelsToGain(jitterDb);
            }

            sound = new SelectedSound(sounds.Variants[index], gain, pitch, sounds.Pan);
            return true;
        }
    }

    /// <summary>Shares a slot with another profile that lacks it (see <see cref="SoundProfileLoader"/>).</summary>
    internal SlotSounds GetSlotForFallback(SoundSlot slot) => _slots[slot];

    public static float DecibelsToGain(double decibels) => (float)Math.Pow(10, decibels / 20);
}

/// <summary>The loaded variants of one slot.</summary>
public sealed class SlotSounds
{
    public SlotSounds(IReadOnlyList<SoundClip> variants, float gain, float pan)
    {
        Variants = variants;
        Gain = gain;
        Pan = pan;
    }

    public IReadOnlyList<SoundClip> Variants { get; }

    public float Gain { get; }

    public float Pan { get; }

    internal int LastVariant { get; set; } = -1;
}
