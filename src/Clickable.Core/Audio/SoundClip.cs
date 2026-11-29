using System;

namespace Clickable.Core.Audio;

/// <summary>
/// A decoded, in-memory sound: 32-bit float samples, interleaved when stereo.
/// Clips are immutable after loading and are shared freely between threads.
/// </summary>
public sealed class SoundClip
{
    public SoundClip(float[] samples, int channels, int sampleRate)
    {
        ArgumentNullException.ThrowIfNull(samples);
        if (channels is not (1 or 2))
        {
            throw new ArgumentOutOfRangeException(nameof(channels), "Only mono and stereo clips are supported.");
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8000);
        if (samples.Length % channels != 0)
        {
            throw new ArgumentException("Sample count must be a multiple of the channel count.", nameof(samples));
        }

        Samples = samples;
        Channels = channels;
        SampleRate = sampleRate;
    }

    /// <summary>Interleaved samples in the range [-1, 1].</summary>
    public float[] Samples { get; }

    public int Channels { get; }

    public int SampleRate { get; }

    public int FrameCount => Samples.Length / Channels;

    public TimeSpan Duration => TimeSpan.FromSeconds((double)FrameCount / SampleRate);

    /// <summary>Returns a copy scaled by <paramref name="gain"/>.</summary>
    public SoundClip WithGain(float gain)
    {
        float[] scaled = new float[Samples.Length];
        for (int i = 0; i < scaled.Length; i++)
        {
            scaled[i] = Samples[i] * gain;
        }

        return new SoundClip(scaled, Channels, SampleRate);
    }
}
