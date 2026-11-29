using System;
using System.Buffers.Binary;
using Clickable.Core.Audio;

namespace Clickable.Core.Tests.Audio;

public class WavFileTests
{
    [Fact]
    public void Round_trips_16_bit_pcm()
    {
        SoundClip original = TestClips.Sine(440, 0.05, 0.5f);
        SoundClip read = WavFile.Read(TestClips.ToWav(original));

        Assert.Equal(1, read.Channels);
        Assert.Equal(48000, read.SampleRate);
        Assert.Equal(original.FrameCount, read.FrameCount);
        Assert.Equal(original.Samples[100], read.Samples[100], 3);
    }

    [Fact]
    public void Reads_32_bit_float_and_sanitises_bad_values()
    {
        byte[] wav = BuildWav(format: 3, channels: 1, rate: 48000, bits: 32, data: Floats(0.5f, float.NaN, 3f, -0.25f));
        SoundClip clip = WavFile.Read(wav);
        Assert.Equal(new[] { 0.5f, 0f, 1f, -0.25f }, clip.Samples);
    }

    [Fact]
    public void Reads_24_bit_pcm_with_negative_values()
    {
        byte[] data = { 0x00, 0x00, 0x40, 0x00, 0x00, 0xC0 }; // +0.5, -0.5
        SoundClip clip = WavFile.Read(BuildWav(1, 1, 48000, 24, data));
        Assert.Equal(0.5f, clip.Samples[0], 4);
        Assert.Equal(-0.5f, clip.Samples[1], 4);
    }

    [Fact]
    public void Rejects_non_wav_data()
    {
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read("not a wav file at all"u8));
    }

    [Fact]
    public void Rejects_too_long_sounds()
    {
        SoundClip longClip = TestClips.Constant(0.1f, 48000 * 3);
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(TestClips.ToWav(longClip)));
    }

    [Fact]
    public void Rejects_more_than_two_channels()
    {
        byte[] wav = BuildWav(1, channels: 6, 48000, 16, new byte[12]);
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(wav));
    }

    [Fact]
    public void Rejects_8_bit_and_compressed_formats()
    {
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(BuildWav(1, 1, 48000, 8, new byte[4])));
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(BuildWav(2, 1, 48000, 4, new byte[4]))); // ADPCM
    }

    [Fact]
    public void Rejects_truncated_chunk()
    {
        byte[] wav = TestClips.ToWav(TestClips.Constant(0.1f, 100));
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(wav.AsSpan(0, wav.Length - 50)));
    }

    [Fact]
    public void Rejects_empty_audio()
    {
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(BuildWav(1, 1, 48000, 16, Array.Empty<byte>())));
    }

    [Fact]
    public void Missing_file_reports_invalid_sound()
    {
        Assert.Throws<InvalidSoundFileException>(() => WavFile.Read(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid() + ".wav")));
    }

    private static byte[] Floats(params float[] values)
    {
        byte[] bytes = new byte[values.Length * 4];
        for (int i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(i * 4), values[i]);
        }

        return bytes;
    }

    private static byte[] BuildWav(ushort format, int channels, int rate, int bits, byte[] data)
    {
        byte[] wav = new byte[44 + data.Length];
        Span<byte> h = wav;
        "RIFF"u8.CopyTo(h);
        BinaryPrimitives.WriteInt32LittleEndian(h[4..], 36 + data.Length);
        "WAVE"u8.CopyTo(h[8..]);
        "fmt "u8.CopyTo(h[12..]);
        BinaryPrimitives.WriteInt32LittleEndian(h[16..], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(h[20..], format);
        BinaryPrimitives.WriteUInt16LittleEndian(h[22..], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(h[24..], rate);
        BinaryPrimitives.WriteInt32LittleEndian(h[28..], rate * channels * bits / 8);
        BinaryPrimitives.WriteUInt16LittleEndian(h[32..], (ushort)(channels * bits / 8));
        BinaryPrimitives.WriteUInt16LittleEndian(h[34..], (ushort)bits);
        "data"u8.CopyTo(h[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(h[40..], data.Length);
        data.CopyTo(h[44..]);
        return wav;
    }
}
