using System;

namespace Clickable.Core.Audio;

/// <summary>
/// Brings every clip to a common perceived level so that sounds from different profiles, and user-supplied
/// files, sit together comfortably. Applied once when a profile is loaded, never on the audio thread.
/// </summary>
/// <remarks>
/// Key sounds are short transients, so integrated loudness (LUFS) is a poor fit. We measure RMS over the
/// loudest 30 ms window instead, which tracks how loud a click feels, then cap the peak so that summing
/// several overlapping clicks rarely reaches the mixer's limiter.
/// </remarks>
public static class LoudnessNormalizer
{
    /// <summary>Target short-term RMS, about −24 dBFS.</summary>
    public const float TargetRms = 0.063f;

    /// <summary>Peak ceiling after normalisation, about −6 dBFS.</summary>
    public const float PeakCeiling = 0.5f;

    private const double WindowSeconds = 0.030;

    public static SoundClip Normalize(SoundClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        float rms = LoudestWindowRms(clip);
        float peak = Peak(clip);
        if (rms <= 1e-6f || peak <= 1e-6f)
        {
            return clip; // Silence stays silence.
        }

        float gain = Math.Min(TargetRms / rms, PeakCeiling / peak);
        return clip.WithGain(gain);
    }

    public static float Peak(SoundClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        float peak = 0;
        foreach (float s in clip.Samples)
        {
            peak = Math.Max(peak, Math.Abs(s));
        }

        return peak;
    }

    /// <summary>Highest RMS of any 30 ms window (channels averaged).</summary>
    public static float LoudestWindowRms(SoundClip clip)
    {
        ArgumentNullException.ThrowIfNull(clip);
        int window = Math.Max(1, (int)(clip.SampleRate * WindowSeconds));
        int frames = clip.FrameCount;
        double[] energy = new double[frames];
        for (int f = 0; f < frames; f++)
        {
            double e = 0;
            for (int c = 0; c < clip.Channels; c++)
            {
                float s = clip.Samples[(f * clip.Channels) + c];
                e += s * s;
            }

            energy[f] = e / clip.Channels;
        }

        double sum = 0;
        double best = 0;
        for (int f = 0; f < frames; f++)
        {
            sum += energy[f];
            if (f >= window)
            {
                sum -= energy[f - window];
            }

            best = Math.Max(best, sum);
        }

        return (float)Math.Sqrt(best / Math.Min(window, frames));
    }
}
