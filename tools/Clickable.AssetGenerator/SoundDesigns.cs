using System;
using System.Collections.Generic;
using Clickable.Core.Keyboard;
using static Clickable.AssetGenerator.Synth;

namespace Clickable.AssetGenerator;

/// <summary>One profile: its manifest text and a recipe list per slot.</summary>
internal sealed record ProfileDesign(
    string Id,
    string Name,
    string Description,
    double GainDb,
    IReadOnlyDictionary<SoundSlot, SlotDesign> Slots);

/// <summary>Recipes for a slot. Several recipes become natural-sounding variants.</summary>
internal sealed record SlotDesign(IReadOnlyList<Recipe> Variants, double GainDb = 0, double Pan = 0);

/// <summary>
/// The sound design for the three built-in profiles. All three share the same structure (so every key is
/// recognisable in each), but differ in material:
/// <list type="bullet">
/// <item><b>Soft</b>: rounded, muffled "thock" — low resonances, little high-frequency noise.</item>
/// <item><b>Mechanical</b>: a crisp switch click followed by a brighter bottom-out, about 8 ms later.</item>
/// <item><b>Minimal</b>: very short, quiet tonal ticks with almost no noise.</item>
/// </list>
/// Navigation cues are pitched: Up glides up, Down glides down, Left/Right differ in pitch and stereo side.
/// </summary>
internal static class SoundDesigns
{
    public static IReadOnlyList<ProfileDesign> All { get; } = new[] { Soft(), Mechanical(), Minimal() };

    private static ProfileDesign Soft()
    {
        var slots = new Dictionary<SoundSlot, SlotDesign>
        {
            [SoundSlot.Typing] = Variants(4, seed => SoftKey(seed, body: 380, brightness: 2600)),
            [SoundSlot.Space] = One(new Recipe(120, new Layer[]
            {
                new Noise(0, 0.35, 5, 120, 1800),
                new Mode(0, 0.9, 210, 28),
                new Mode(0, 0.5, 430, 15),
                new Mode(14, 0.25, 260, 14), // stabiliser settling, very soft
            }, LowPassHz: 3200, Seed: 11)),
            [SoundSlot.Enter] = One(new Recipe(150, new Layer[]
            {
                new Noise(0, 0.4, 6, 100, 2000),
                new Mode(0, 1.0, 170, 38),
                new Mode(0, 0.55, 330, 22),
                new Mode(11, 0.45, 240, 26),
                new Mode(11, 0.2, 600, 10),
            }, LowPassHz: 3000, Seed: 12)),
            [SoundSlot.Backspace] = One(new Recipe(80, new Layer[]
            {
                new Noise(0, 0.35, 3, 150, 1800),
                new Mode(0, 0.8, 300, 14),
                new Mode(0, 0.35, 640, 8),
            }, LowPassHz: 2400, Seed: 13)),
            [SoundSlot.Delete] = One(new Recipe(85, new Layer[]
            {
                new Noise(0, 0.3, 2, 400, 3200),
                new Mode(0, 0.6, 820, 7),
                new Noise(22, 0.18, 2, 400, 3200),
                new Mode(22, 0.4, 700, 7),
            }, LowPassHz: 3400, Seed: 14)),
            [SoundSlot.Tab] = One(new Recipe(70, new Layer[]
            {
                new Noise(0, 0.3, 12, 700, 2200, AttackMs: 6),
                new Mode(2, 0.4, 1050, 8),
            }, LowPassHz: 2600, Seed: 15)),
            [SoundSlot.Escape] = One(new Recipe(110, new Layer[]
            {
                new Mode(0, 0.6, 880, 14, Glide: -0.03, AttackMs: 2),
                new Mode(38, 0.5, 660, 18, Glide: -0.03, AttackMs: 2),
            }, LowPassHz: 3000, Seed: 16)),
            [SoundSlot.CapsLockOn] = One(TwoNote(560, 840, LowPassHz: 3200, seed: 17)),
            [SoundSlot.CapsLockOff] = One(TwoNote(840, 560, LowPassHz: 3200, seed: 18)),
            [SoundSlot.Shift] = One(Modifier(240, 12, noise: 0.15, seed: 19, lowPass: 1800)),
            [SoundSlot.Ctrl] = One(Modifier(420, 9, noise: 0.2, seed: 20, lowPass: 2600, overtone: 1250)),
            [SoundSlot.Alt] = One(Modifier(520, 10, noise: 0.12, seed: 21, lowPass: 2600, overtone: 1040)),
            [SoundSlot.Windows] = One(new Recipe(50, new Layer[] { new Mode(0, 0.5, 980, 9, AttackMs: 1.5) }, LowPassHz: 2600, Seed: 22)),
            [SoundSlot.ArrowUp] = One(Navigation(820, glide: 0.10, lowPass: 3000, seed: 23)),
            [SoundSlot.ArrowDown] = One(Navigation(700, glide: -0.10, lowPass: 3000, seed: 24)),
            [SoundSlot.ArrowLeft] = new SlotDesign(new[] { Navigation(640, 0, 3000, 25) }, Pan: -0.45),
            [SoundSlot.ArrowRight] = new SlotDesign(new[] { Navigation(760, 0, 3000, 26) }, Pan: 0.45),
        };

        return new ProfileDesign("soft", "Soft", "Rounded, muffled keys. Gentle enough for long sessions.", 0, slots);
    }

    private static ProfileDesign Mechanical()
    {
        var slots = new Dictionary<SoundSlot, SlotDesign>
        {
            [SoundSlot.Typing] = Variants(4, seed => MechanicalKey(seed, bottomOut: 1500, body: 650)),
            [SoundSlot.Space] = One(new Recipe(110, new Layer[]
            {
                new Noise(0, 0.5, 1.5, 2500, 7000),
                new Noise(9, 0.45, 4, 500, 4000),
                new Mode(9, 0.7, 420, 18),
                new Mode(9, 0.35, 1100, 8),
                new Noise(20, 0.18, 3, 1500, 5000), // stabiliser rattle
            }, LowPassHz: 7000, Seed: 31)),
            [SoundSlot.Enter] = One(new Recipe(125, new Layer[]
            {
                new Noise(0, 0.5, 1.5, 2500, 7000),
                new Noise(10, 0.55, 5, 300, 3500),
                new Mode(10, 0.85, 330, 24),
                new Mode(10, 0.4, 900, 10),
                new Noise(22, 0.15, 3, 1500, 5000),
            }, LowPassHz: 6500, Seed: 32)),
            [SoundSlot.Backspace] = One(new Recipe(75, new Layer[]
            {
                new Noise(0, 0.4, 1.2, 2500, 6000),
                new Noise(8, 0.4, 3, 400, 2800),
                new Mode(8, 0.6, 520, 11),
            }, LowPassHz: 5000, Seed: 33)),
            [SoundSlot.Delete] = One(new Recipe(80, new Layer[]
            {
                new Noise(0, 0.45, 1.0, 3000, 7000),
                new Mode(6, 0.45, 1300, 6),
                new Noise(20, 0.25, 1.0, 3000, 7000),
                new Mode(26, 0.3, 1150, 6),
            }, LowPassHz: 6500, Seed: 34)),
            [SoundSlot.Tab] = One(new Recipe(65, new Layer[]
            {
                new Noise(0, 0.35, 1.2, 3000, 7000),
                new Noise(6, 0.25, 9, 1200, 3500, AttackMs: 4),
                new Mode(6, 0.35, 1600, 6),
            }, LowPassHz: 5000, Seed: 35)),
            [SoundSlot.Escape] = One(new Recipe(100, new Layer[]
            {
                new Noise(0, 0.35, 1.2, 2500, 6500),
                new Mode(4, 0.45, 1250, 10, Glide: -0.05, AttackMs: 1),
                new Mode(36, 0.35, 940, 12, Glide: -0.05, AttackMs: 1),
            }, LowPassHz: 6000, Seed: 36)),
            [SoundSlot.CapsLockOn] = One(WithClick(TwoNote(900, 1350, LowPassHz: 6000, seed: 37))),
            [SoundSlot.CapsLockOff] = One(WithClick(TwoNote(1350, 900, LowPassHz: 6000, seed: 38))),
            [SoundSlot.Shift] = One(Modifier(520, 8, noise: 0.35, seed: 39, lowPass: 5000, noiseHigh: 6000)),
            [SoundSlot.Ctrl] = One(Modifier(760, 7, noise: 0.35, seed: 40, lowPass: 5500, overtone: 1900, noiseHigh: 6500)),
            [SoundSlot.Alt] = One(Modifier(880, 7, noise: 0.3, seed: 41, lowPass: 5500, overtone: 1760, noiseHigh: 6500)),
            [SoundSlot.Windows] = One(new Recipe(50, new Layer[]
            {
                new Noise(0, 0.25, 1, 3000, 7000),
                new Mode(2, 0.45, 1500, 7, AttackMs: 1),
            }, LowPassHz: 6000, Seed: 42)),
            [SoundSlot.ArrowUp] = One(WithClick(Navigation(1250, 0.10, 6000, 43))),
            [SoundSlot.ArrowDown] = One(WithClick(Navigation(1050, -0.10, 6000, 44))),
            [SoundSlot.ArrowLeft] = new SlotDesign(new[] { WithClick(Navigation(950, 0, 6000, 45)) }, Pan: -0.45),
            [SoundSlot.ArrowRight] = new SlotDesign(new[] { WithClick(Navigation(1130, 0, 6000, 46)) }, Pan: 0.45),
        };

        return new ProfileDesign("mechanical", "Mechanical", "Crisp switch click and bright bottom-out, like a tactile mechanical keyboard.", 0, slots);
    }

    private static ProfileDesign Minimal()
    {
        var slots = new Dictionary<SoundSlot, SlotDesign>
        {
            [SoundSlot.Typing] = Variants(4, seed => new Recipe(30, new Layer[]
            {
                new Mode(0, 0.6, Jitter(seed, 1900, 0.05), 3.5, AttackMs: 0.6),
                new Noise(0, 0.08, 1, 2000, 6000),
            }, LowPassHz: 5000, Seed: 50 + seed)),
            [SoundSlot.Space] = One(new Recipe(40, new Layer[] { new Mode(0, 0.6, 1300, 6, AttackMs: 0.8) }, LowPassHz: 4000, Seed: 61)),
            [SoundSlot.Enter] = One(new Recipe(80, new Layer[]
            {
                new Mode(0, 0.6, 990, 9, AttackMs: 1),
                new Mode(24, 0.5, 740, 14, AttackMs: 1),
            }, LowPassHz: 4000, Seed: 62)),
            [SoundSlot.Backspace] = One(new Recipe(35, new Layer[] { new Mode(0, 0.6, 1450, 4.5, Glide: -0.08, AttackMs: 0.8) }, LowPassHz: 4000, Seed: 63)),
            [SoundSlot.Delete] = One(new Recipe(50, new Layer[]
            {
                new Mode(0, 0.5, 1650, 3.5, AttackMs: 0.6),
                new Mode(16, 0.4, 1650, 3.5, AttackMs: 0.6),
            }, LowPassHz: 4500, Seed: 64)),
            [SoundSlot.Tab] = One(new Recipe(35, new Layer[] { new Mode(0, 0.5, 2300, 4, Glide: 0.06, AttackMs: 1) }, LowPassHz: 5000, Seed: 65)),
            [SoundSlot.Escape] = One(new Recipe(70, new Layer[]
            {
                new Mode(0, 0.5, 1180, 7, AttackMs: 1),
                new Mode(26, 0.4, 880, 9, AttackMs: 1),
            }, LowPassHz: 4000, Seed: 66)),
            [SoundSlot.CapsLockOn] = One(TwoNote(1050, 1580, LowPassHz: 4500, seed: 67, decayMs: 8)),
            [SoundSlot.CapsLockOff] = One(TwoNote(1580, 1050, LowPassHz: 4500, seed: 68, decayMs: 8)),
            [SoundSlot.Shift] = One(new Recipe(25, new Layer[] { new Mode(0, 0.5, 1150, 3, AttackMs: 0.8) }, LowPassHz: 3500, Seed: 69)),
            [SoundSlot.Ctrl] = One(new Recipe(25, new Layer[] { new Mode(0, 0.5, 1400, 3, AttackMs: 0.8) }, LowPassHz: 4000, Seed: 70)),
            [SoundSlot.Alt] = One(new Recipe(25, new Layer[] { new Mode(0, 0.5, 1250, 3, Glide: 0.05, AttackMs: 0.8) }, LowPassHz: 4000, Seed: 71)),
            [SoundSlot.Windows] = One(new Recipe(30, new Layer[] { new Mode(0, 0.5, 1700, 4, AttackMs: 1) }, LowPassHz: 4500, Seed: 72)),
            [SoundSlot.ArrowUp] = One(new Recipe(40, new Layer[] { new Mode(0, 0.6, 1500, 6, Glide: 0.12, AttackMs: 1) }, LowPassHz: 4500, Seed: 73)),
            [SoundSlot.ArrowDown] = One(new Recipe(40, new Layer[] { new Mode(0, 0.6, 1300, 6, Glide: -0.12, AttackMs: 1) }, LowPassHz: 4500, Seed: 74)),
            [SoundSlot.ArrowLeft] = new SlotDesign(new[] { new Recipe(40, new Layer[] { new Mode(0, 0.6, 1200, 6, AttackMs: 1) }, LowPassHz: 4500, Seed: 75) }, Pan: -0.45),
            [SoundSlot.ArrowRight] = new SlotDesign(new[] { new Recipe(40, new Layer[] { new Mode(0, 0.6, 1400, 6, AttackMs: 1) }, LowPassHz: 4500, Seed: 76) }, Pan: 0.45),
        };

        return new ProfileDesign("minimal", "Minimal", "Tiny, quiet tonal ticks. Barely there, but still informative.", -3, slots);
    }

    private static Recipe SoftKey(int seed, double body, double brightness) => new(70, new Layer[]
    {
        new Noise(0, 0.4, 3.5, 150, Jitter(seed, brightness, 0.08)),
        new Mode(0, 0.8, Jitter(seed, body, 0.06), 16),
        new Mode(0, 0.4, Jitter(seed + 100, body * 2.05, 0.05), 9),
        new Mode(0, 0.2, Jitter(seed + 200, body * 3.1, 0.05), 5),
    }, LowPassHz: 3800, Seed: 1 + seed);

    private static Recipe MechanicalKey(int seed, double bottomOut, double body) => new(80, new Layer[]
    {
        new Noise(0, 0.55, 1.2, 2800, 7500),                                   // switch click
        new Mode(0, 0.25, Jitter(seed, 3600, 0.05), 2.5),
        new Noise(8.5, 0.45, 3, 600, 4500),                                    // bottom-out
        new Mode(8.5, 0.55, Jitter(seed + 100, bottomOut, 0.06), 7),
        new Mode(8.5, 0.45, Jitter(seed + 200, body, 0.05), 13),
    }, LowPassHz: 8000, Seed: 30 + seed);

    private static Recipe Modifier(double frequency, double decayMs, double noise, int seed, double lowPass, double overtone = 0, double noiseHigh = 2000)
    {
        var layers = new List<Layer>
        {
            new Noise(0, noise, 2, 150, noiseHigh),
            new Mode(0, 0.6, frequency, decayMs),
        };
        if (overtone > 0)
        {
            layers.Add(new Mode(0, 0.2, overtone, decayMs / 2));
        }

        return new Recipe(55, layers, lowPass, seed);
    }

    private static Recipe Navigation(double frequency, double glide, double lowPass, int seed) => new(70, new Layer[]
    {
        new Noise(0, 0.15, 1.5, 300, 2500),
        new Mode(0, 0.65, frequency, 11, Glide: glide, AttackMs: 1.2),
        new Mode(0, 0.15, frequency * 2, 5, Glide: glide, AttackMs: 1.2),
    }, lowPass, seed);

    private static Recipe TwoNote(double first, double second, double LowPassHz, int seed, double decayMs = 14) => new(115, new Layer[]
    {
        new Mode(0, 0.55, first, decayMs, AttackMs: 1.5),
        new Mode(45, 0.55, second, decayMs * 1.2, AttackMs: 1.5),
    }, LowPassHz, seed);

    /// <summary>Adds the Mechanical profile's switch click in front of a tonal cue.</summary>
    private static Recipe WithClick(Recipe recipe)
    {
        var layers = new List<Layer> { new Noise(0, 0.35, 1, 2800, 7000) };
        foreach (Layer layer in recipe.Layers)
        {
            layers.Add(layer with { StartMs = layer.StartMs + 3 });
        }

        return recipe with { Layers = layers, LengthMs = recipe.LengthMs + 3 };
    }

    private static SlotDesign One(Recipe recipe) => new(new[] { recipe });

    private static SlotDesign Variants(int count, Func<int, Recipe> create)
    {
        var recipes = new Recipe[count];
        for (int i = 0; i < count; i++)
        {
            recipes[i] = create(i);
        }

        return new SlotDesign(recipes);
    }

    /// <summary>Deterministic ±<paramref name="spread"/> variation of <paramref name="value"/> per variant.</summary>
    private static double Jitter(int seed, double value, double spread)
    {
        double unit = new Random(seed * 7919 + 17).NextDouble() * 2 - 1;
        return value * (1 + (unit * spread));
    }
}
