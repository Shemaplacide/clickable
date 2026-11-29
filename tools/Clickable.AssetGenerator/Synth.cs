using System;
using System.Collections.Generic;

namespace Clickable.AssetGenerator;

/// <summary>
/// A tiny offline synthesiser for key sounds. A sound is a list of layers mixed together and then shaped:
/// <list type="bullet">
/// <item><see cref="Noise"/>: a filtered noise burst — the "tick" of plastic and metal contacts.</item>
/// <item><see cref="Mode"/>: a decaying sine — one resonance of the keycap, plate or case (modal synthesis).</item>
/// </list>
/// Every layer starts with a short raised-cosine attack and the whole sound ends with a fade, so there are
/// no sharp edges (harsh peaks) and no long ringing.
/// </summary>
internal static class Synth
{
    public const int SampleRate = 48000;

    public abstract record Layer(double StartMs, double Amplitude);

    /// <summary>Noise burst, band-limited between <paramref name="HighPassHz"/> and <paramref name="LowPassHz"/>.</summary>
    public sealed record Noise(double StartMs, double Amplitude, double DecayMs, double HighPassHz, double LowPassHz, double AttackMs = 0.4)
        : Layer(StartMs, Amplitude);

    /// <summary>Damped sine. <paramref name="Glide"/> bends the pitch by that fraction (e.g. 0.08 = up 8%).</summary>
    public sealed record Mode(double StartMs, double Amplitude, double FrequencyHz, double DecayMs, double Glide = 0, double AttackMs = 0.3)
        : Layer(StartMs, Amplitude);

    /// <summary>Complete recipe for one WAV file.</summary>
    public sealed record Recipe(double LengthMs, IReadOnlyList<Layer> Layers, double LowPassHz = 12000, int Seed = 1);

    public static float[] Render(Recipe recipe)
    {
        int length = (int)(recipe.LengthMs * SampleRate / 1000);
        double[] mix = new double[length];
        var random = new Random(recipe.Seed);

        foreach (Layer layer in recipe.Layers)
        {
            double[] rendered = layer switch
            {
                Noise noise => RenderNoise(noise, length, random),
                Mode mode => RenderMode(mode, length, random),
                _ => throw new NotSupportedException(layer.GetType().Name),
            };

            for (int i = 0; i < length; i++)
            {
                mix[i] += rendered[i];
            }
        }

        LowPass(mix, recipe.LowPassHz);
        HighPass(mix, 40); // Remove DC/sub-bass that small speakers cannot reproduce.
        ApplyFadeOut(mix, fadeMs: Math.Min(12, recipe.LengthMs / 3));

        float[] output = new float[length];
        for (int i = 0; i < length; i++)
        {
            output[i] = (float)mix[i];
        }

        return output;
    }

    private static double[] RenderNoise(Noise noise, int length, Random random)
    {
        double[] buffer = new double[length];
        int start = MsToSamples(noise.StartMs);
        double decay = MsToSamples(noise.DecayMs);
        double attack = Math.Max(1, MsToSamples(noise.AttackMs));
        for (int i = start; i < length; i++)
        {
            double t = i - start;
            double envelope = Attack(t, attack) * Math.Exp(-t / decay);
            if (envelope < 1e-5 && t > attack)
            {
                break;
            }

            buffer[i] = ((random.NextDouble() * 2) - 1) * envelope * noise.Amplitude;
        }

        // Two passes of each filter give a gentle 12 dB/octave slope.
        for (int pass = 0; pass < 2; pass++)
        {
            HighPass(buffer, noise.HighPassHz);
            LowPass(buffer, noise.LowPassHz);
        }

        return buffer;
    }

    private static double[] RenderMode(Mode mode, int length, Random random)
    {
        double[] buffer = new double[length];
        int start = MsToSamples(mode.StartMs);
        double decay = MsToSamples(mode.DecayMs);
        double attack = Math.Max(1, MsToSamples(mode.AttackMs));
        double glideTime = decay * 1.5;
        double phase = random.NextDouble() * Math.PI * 2;
        for (int i = start; i < length; i++)
        {
            double t = i - start;
            double envelope = Attack(t, attack) * Math.Exp(-t / decay);
            if (envelope < 1e-5 && t > attack)
            {
                break;
            }

            double frequency = mode.FrequencyHz * (1 + (mode.Glide * (1 - Math.Exp(-t / glideTime))));
            phase += 2 * Math.PI * frequency / SampleRate;
            buffer[i] = Math.Sin(phase) * envelope * mode.Amplitude;
        }

        return buffer;
    }

    /// <summary>Raised-cosine attack: smooth onset instead of a step.</summary>
    private static double Attack(double t, double attackSamples) =>
        t >= attackSamples ? 1 : 0.5 - (0.5 * Math.Cos(Math.PI * t / attackSamples));

    private static void ApplyFadeOut(double[] buffer, double fadeMs)
    {
        int fade = Math.Min(buffer.Length, MsToSamples(fadeMs));
        for (int i = 0; i < fade; i++)
        {
            int index = buffer.Length - fade + i;
            buffer[index] *= 0.5 + (0.5 * Math.Cos(Math.PI * i / fade));
        }
    }

    /// <summary>One-pole low-pass filter (in place).</summary>
    private static void LowPass(double[] buffer, double cutoffHz)
    {
        if (cutoffHz >= SampleRate / 2.0)
        {
            return;
        }

        double alpha = 1 - Math.Exp(-2 * Math.PI * cutoffHz / SampleRate);
        double state = 0;
        for (int i = 0; i < buffer.Length; i++)
        {
            state += alpha * (buffer[i] - state);
            buffer[i] = state;
        }
    }

    /// <summary>One-pole high-pass filter (in place).</summary>
    private static void HighPass(double[] buffer, double cutoffHz)
    {
        if (cutoffHz <= 0)
        {
            return;
        }

        double rc = 1 / (2 * Math.PI * cutoffHz);
        double dt = 1.0 / SampleRate;
        double alpha = rc / (rc + dt);
        double previousInput = 0;
        double previousOutput = 0;
        for (int i = 0; i < buffer.Length; i++)
        {
            double output = alpha * (previousOutput + buffer[i] - previousInput);
            previousInput = buffer[i];
            previousOutput = output;
            buffer[i] = output;
        }
    }

    private static int MsToSamples(double ms) => (int)(ms * SampleRate / 1000);
}
