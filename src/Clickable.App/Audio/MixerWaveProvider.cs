using System;
using System.Runtime.InteropServices;
using Clickable.Core.Audio;
using NAudio.Wave;

namespace Clickable.App.Audio;

/// <summary>Adapts <see cref="VoiceMixer"/> (float samples) to NAudio's byte-oriented <see cref="IWaveProvider"/>.</summary>
internal sealed class MixerWaveProvider : IWaveProvider
{
    private readonly VoiceMixer _mixer;

    public MixerWaveProvider(VoiceMixer mixer)
    {
        _mixer = mixer;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(mixer.SampleRate, mixer.Channels);
    }

    public WaveFormat WaveFormat { get; }

    /// <summary>Called on NAudio's real-time playback thread. Always fills the buffer (silence when idle).</summary>
    public int Read(Span<byte> buffer)
    {
        int usable = buffer.Length - (buffer.Length % (sizeof(float) * _mixer.Channels));
        _mixer.Read(MemoryMarshal.Cast<byte, float>(buffer[..usable]));
        buffer[usable..].Clear();
        return buffer.Length;
    }
}
