using System;
using Clickable.Core.Audio;

namespace Clickable.Core.Tests.Audio;

internal static class TestClips
{
    public static SoundClip Constant(float value, int frames, int channels = 1, int rate = 48000)
    {
        float[] samples = new float[frames * channels];
        Array.Fill(samples, value);
        return new SoundClip(samples, channels, rate);
    }

    public static SoundClip Sine(double hz, double seconds, float amplitude, int rate = 48000)
    {
        int frames = (int)(seconds * rate);
        float[] samples = new float[frames];
        for (int i = 0; i < frames; i++)
        {
            samples[i] = amplitude * (float)Math.Sin(2 * Math.PI * hz * i / rate);
        }

        return new SoundClip(samples, 1, rate);
    }

    public static byte[] ToWav(SoundClip clip)
    {
        using var stream = new System.IO.MemoryStream();
        WavFile.Write16BitPcm(stream, clip);
        return stream.ToArray();
    }
}
