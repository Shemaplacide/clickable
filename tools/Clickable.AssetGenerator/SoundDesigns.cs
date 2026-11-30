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
/// The sound design for the built-in profiles. All share the same structure (so every key is recognisable in
/// each), but differ in material:
/// <list type="bullet">
/// <item><b>Soft</b>: rounded, muffled "thock" — low resonances, little high-frequency noise.</item>
/// <item><b>Mechanical</b>: a crisp switch click followed by a brighter bottom-out, about 8 ms later.</item>
/// <item><b>Minimal</b>: very short, quiet tonal ticks with almost no noise.</item>
/// <item><b>Typewriter</b>: a hard type-bar strike with metallic ring; Enter rings a small bell.</item>
/// <item><b>Bubble</b>: soft rising "pops", like bubbles.</item>
/// <item><b>Wood</b>: hollow wooden-block knocks with a marimba-like overtone.</item>
/// <item><b>Retro</b>: short square-wave beeps, like an old computer.</item>
/// </list>
/// The last four are built by <see cref="FromVoice"/> from one "hit" sound and one "tone" sound each.
/// Navigation cues are pitched: Up glides up, Down glides down, Left/Right differ in pitch and stereo side.
/// </summary>
internal static class SoundDesigns
{
    public static IReadOnlyList<ProfileDesign> All { get; } = new[]
    {
        Soft(), Mechanical(), Minimal(), Typewriter(), Bubble(), Wood(), Retro(),
    };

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

    private static ProfileDesign Typewriter()
    {
        // A type bar striking the platen: hard noise crack, metallic ring and a dull thud from the frame.
        Recipe Hit(double scale, int seed) => new(95, new Layer[]
        {
            new Noise(0, 0.7, 1.4, 1500, 9000),
            new Mode(0, 0.35, Jitter(seed, 2300 * scale, 0.05), 7),
            new Mode(0, 0.3, Jitter(seed + 50, 3450 * scale, 0.05), 4),
            new Noise(3, 0.45, 6, 120, 900),
            new Mode(3, 0.5, Jitter(seed + 100, 170 * scale, 0.05), 14),
        }, LowPassHz: 9000, Seed: 100 + seed);
        Recipe Tone(double frequency, double glide, int seed) => new(70, new Layer[]
        {
            new Noise(0, 0.25, 1, 1500, 8000),
            new Mode(0, 0.55, frequency, 14, Glide: glide, AttackMs: 0.6),
            new Mode(0, 0.25, frequency * 2.76, 6, Glide: glide, AttackMs: 0.6),
        }, LowPassHz: 9000, Seed: seed);

        // Enter: the carriage-return bell, the most recognisable typewriter sound.
        var bell = new Recipe(190, new Layer[]
        {
            new Noise(0, 0.5, 1.5, 1500, 9000),
            new Mode(4, 0.7, 2450, 60, AttackMs: 0.5),
            new Mode(4, 0.35, 6125, 30, AttackMs: 0.5),
            new Mode(4, 0.25, 3920, 40, AttackMs: 0.5),
        }, LowPassHz: 10000, Seed: 121);

        return FromVoice("typewriter", "Typewriter", "Hard type-bar strikes with a metallic ring. Enter rings the carriage bell.",
            -1, Hit, Tone, toneBase: 1800, enter: bell, seedBase: 110);
    }

    private static ProfileDesign Bubble()
    {
        // A pop: a sine that sweeps upwards quickly, as an air bubble does when it bursts at the surface.
        Recipe Hit(double scale, int seed) => new(50, new Layer[]
        {
            new Mode(0, 0.8, Jitter(seed, 520 * scale, 0.08), 11, Glide: 0.55, AttackMs: 1.2),
            new Mode(0, 0.15, Jitter(seed + 30, 1040 * scale, 0.08), 5, Glide: 0.55, AttackMs: 1.2),
            new Noise(0, 0.06, 1, 400, 3000),
        }, LowPassHz: 4500, Seed: 200 + seed);
        Recipe Tone(double frequency, double glide, int seed) => new(60, new Layer[]
        {
            new Mode(0, 0.7, frequency, 14, Glide: 0.35 + glide, AttackMs: 1.5),
        }, LowPassHz: 4500, Seed: seed);

        return FromVoice("bubble", "Bubble", "Soft, rounded pops. Playful and quiet.", 0, Hit, Tone, toneBase: 700, enter: null, seedBase: 210);
    }

    private static ProfileDesign Wood()
    {
        // A small wooden block: strong fundamental, the typical non-harmonic 2.76x bar overtone, a short knock.
        Recipe Hit(double scale, int seed) => new(60, new Layer[]
        {
            new Noise(0, 0.3, 1, 500, 4000),
            new Mode(0, 0.85, Jitter(seed, 820 * scale, 0.05), 13, AttackMs: 0.5),
            new Mode(0, 0.3, Jitter(seed + 40, 820 * 2.76 * scale, 0.05), 5, AttackMs: 0.5),
            new Mode(0, 0.2, Jitter(seed + 80, 410 * scale, 0.05), 9),
        }, LowPassHz: 5500, Seed: 300 + seed);
        Recipe Tone(double frequency, double glide, int seed) => new(75, new Layer[]
        {
            new Noise(0, 0.2, 1, 500, 4000),
            new Mode(0, 0.75, frequency, 18, Glide: glide, AttackMs: 0.5),
            new Mode(0, 0.25, frequency * 2.76, 7, Glide: glide, AttackMs: 0.5),
        }, LowPassHz: 5500, Seed: seed);

        return FromVoice("wood", "Wood", "Hollow wooden knocks with a warm, marimba-like tone.", 0, Hit, Tone, toneBase: 1000, enter: null, seedBase: 310);
    }

    private static ProfileDesign Retro()
    {
        // Square-ish waves (odd harmonics at 1/n amplitude) like an early home computer's beeper.
        Recipe Hit(double scale, int seed) => new(40, Square(0, Jitter(seed, 1320 * scale, 0.03), 0.55, 40, 0), LowPassHz: 7000, Seed: 400 + seed);
        Recipe Tone(double frequency, double glide, int seed) => new(70, Square(0, frequency, 0.5, 70, glide), LowPassHz: 7000, Seed: seed);

        return FromVoice("retro", "Retro", "Short square-wave beeps, like an old home computer.", -4, Hit, Tone, toneBase: 1050, enter: null, seedBase: 410);
    }

    /// <summary>
    /// Approximates a square wave with a gently decaying envelope. A true held square would ring; long
    /// decays here keep the "beep" shape while the recipe length and the final fade keep it short.
    /// </summary>
    private static Layer[] Square(double startMs, double frequency, double amplitude, double lengthMs, double glide) => new Layer[]
    {
        new Mode(startMs, amplitude, frequency, lengthMs * 0.5, Glide: glide, AttackMs: 0.8),
        new Mode(startMs, amplitude / 3, frequency * 3, lengthMs * 0.5, Glide: glide, AttackMs: 0.8),
        new Mode(startMs, amplitude / 5, frequency * 5, lengthMs * 0.5, Glide: glide, AttackMs: 0.8),
    };

    /// <summary>
    /// Builds a complete profile from two building blocks, so each key keeps the same role in every profile:
    /// <paramref name="hit"/> makes a key strike at a pitch scale (1 = ordinary key), and <paramref name="tone"/>
    /// makes a short pitched cue used for navigation and toggles.
    /// </summary>
    private static ProfileDesign FromVoice(
        string id,
        string name,
        string description,
        double gainDb,
        Func<double, int, Recipe> hit,
        Func<double, double, int, Recipe> tone,
        double toneBase,
        Recipe? enter,
        int seedBase)
    {
        var slots = new Dictionary<SoundSlot, SlotDesign>
        {
            [SoundSlot.Typing] = Variants(4, seed => hit(1, seed)),
            [SoundSlot.Space] = One(Stretch(hit(0.7, seedBase + 1), 1.4)),
            [SoundSlot.Enter] = One(enter ?? Combine(Stretch(hit(0.6, seedBase + 2), 1.4), tone(toneBase * 0.75, 0, seedBase + 3), offsetMs: 30)),
            [SoundSlot.Backspace] = One(Combine(hit(1.2, seedBase + 4), tone(toneBase * 1.1, -0.1, seedBase + 5), offsetMs: 0, secondGain: 0.4)),
            [SoundSlot.Delete] = One(Combine(hit(1.35, seedBase + 6), hit(1.35, seedBase + 7), offsetMs: 22)),
            [SoundSlot.Tab] = One(tone(toneBase * 1.5, 0.06, seedBase + 8)),
            [SoundSlot.Escape] = One(Combine(tone(toneBase * 1.2, -0.03, seedBase + 9), tone(toneBase * 0.9, -0.03, seedBase + 10), offsetMs: 40)),
            [SoundSlot.CapsLockOn] = One(Combine(tone(toneBase, 0, seedBase + 11), tone(toneBase * 1.5, 0, seedBase + 12), offsetMs: 45)),
            [SoundSlot.CapsLockOff] = One(Combine(tone(toneBase * 1.5, 0, seedBase + 13), tone(toneBase, 0, seedBase + 14), offsetMs: 45)),
            [SoundSlot.Shift] = One(Scale(hit(0.8, seedBase + 15), 0.7)),
            [SoundSlot.Ctrl] = One(Scale(hit(1.1, seedBase + 16), 0.7)),
            [SoundSlot.Alt] = One(Scale(hit(1.25, seedBase + 17), 0.7)),
            [SoundSlot.Windows] = One(Scale(tone(toneBase * 1.7, 0, seedBase + 18), 0.7)),
            [SoundSlot.ArrowUp] = One(tone(toneBase * 1.2, 0.1, seedBase + 19)),
            [SoundSlot.ArrowDown] = One(tone(toneBase, -0.1, seedBase + 20)),
            [SoundSlot.ArrowLeft] = new SlotDesign(new[] { tone(toneBase * 0.95, 0, seedBase + 21) }, Pan: -0.45),
            [SoundSlot.ArrowRight] = new SlotDesign(new[] { tone(toneBase * 1.1, 0, seedBase + 22) }, Pan: 0.45),
        };

        return new ProfileDesign(id, name, description, gainDb, slots);
    }

    /// <summary>Plays <paramref name="second"/> <paramref name="offsetMs"/> after <paramref name="first"/> starts.</summary>
    private static Recipe Combine(Recipe first, Recipe second, double offsetMs, double secondGain = 1)
    {
        var layers = new List<Layer>(first.Layers);
        foreach (Layer layer in second.Layers)
        {
            layers.Add(layer with { StartMs = layer.StartMs + offsetMs, Amplitude = layer.Amplitude * secondGain });
        }

        double length = Math.Min(190, Math.Max(first.LengthMs, second.LengthMs + offsetMs));
        return first with { Layers = layers, LengthMs = length };
    }

    /// <summary>Makes a sound longer (slower decays), e.g. for the bigger Space and Enter keys.</summary>
    private static Recipe Stretch(Recipe recipe, double factor)
    {
        var layers = new List<Layer>();
        foreach (Layer layer in recipe.Layers)
        {
            layers.Add(layer switch
            {
                Noise noise => noise with { DecayMs = noise.DecayMs * factor },
                Mode mode => mode with { DecayMs = mode.DecayMs * factor },
                _ => layer,
            });
        }

        return recipe with { Layers = layers, LengthMs = Math.Min(190, recipe.LengthMs * factor) };
    }

    private static Recipe Scale(Recipe recipe, double gain)
    {
        var layers = new List<Layer>();
        foreach (Layer layer in recipe.Layers)
        {
            layers.Add(layer with { Amplitude = layer.Amplitude * gain });
        }

        return recipe with { Layers = layers };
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
