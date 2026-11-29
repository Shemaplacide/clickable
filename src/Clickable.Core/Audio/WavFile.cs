using System;
using System.Buffers.Binary;
using System.IO;

namespace Clickable.Core.Audio;

/// <summary>
/// Minimal, strict reader/writer for RIFF WAVE files. Supports 16/24-bit PCM and 32-bit float,
/// mono or stereo, including WAVE_FORMAT_EXTENSIBLE headers.
/// </summary>
/// <remarks>
/// A dedicated parser (rather than a general decoder) keeps validation explicit: every file in a sound
/// profile, including user-supplied ones, passes through the same size, duration and format checks.
/// </remarks>
public static class WavFile
{
    /// <summary>Largest WAV file accepted, in bytes.</summary>
    public const long MaxFileBytes = 4 * 1024 * 1024;

    /// <summary>Longest sound accepted. Key sounds should be far shorter; this blocks accidental music files.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromSeconds(2);

    private const ushort FormatPcm = 1;
    private const ushort FormatIeeeFloat = 3;
    private const ushort FormatExtensible = 0xFFFE;

    /// <summary>Reads and validates a WAV file from disk.</summary>
    public static SoundClip Read(string path)
    {
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            throw new InvalidSoundFileException($"File not found: {info.Name}");
        }

        if (info.Length > MaxFileBytes)
        {
            throw new InvalidSoundFileException($"{info.Name} is larger than {MaxFileBytes / (1024 * 1024)} MB.");
        }

        return Read(File.ReadAllBytes(path));
    }

    /// <summary>Parses and validates WAV bytes.</summary>
    public static SoundClip Read(ReadOnlySpan<byte> data)
    {
        if (data.Length > MaxFileBytes)
        {
            throw new InvalidSoundFileException("WAV data is too large.");
        }

        if (data.Length < 12 || !data[..4].SequenceEqual("RIFF"u8) || !data.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            throw new InvalidSoundFileException("Not a RIFF/WAVE file.");
        }

        WaveFormatInfo? format = null;
        ReadOnlySpan<byte> sampleData = default;
        bool foundData = false;

        int offset = 12;
        while (offset + 8 <= data.Length)
        {
            ReadOnlySpan<byte> chunkId = data.Slice(offset, 4);
            uint chunkSize = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset + 4, 4));
            int bodyStart = offset + 8;
            if (chunkSize > (uint)(data.Length - bodyStart))
            {
                throw new InvalidSoundFileException("Chunk extends past the end of the file.");
            }

            ReadOnlySpan<byte> body = data.Slice(bodyStart, (int)chunkSize);
            if (chunkId.SequenceEqual("fmt "u8))
            {
                format = ParseFormat(body);
            }
            else if (chunkId.SequenceEqual("data"u8))
            {
                sampleData = body;
                foundData = true;
            }

            // Chunks are word-aligned: odd-sized chunks are followed by one padding byte.
            offset = bodyStart + (int)chunkSize + (int)(chunkSize & 1);
        }

        if (format is not WaveFormatInfo fmt)
        {
            throw new InvalidSoundFileException("Missing 'fmt ' chunk.");
        }

        if (!foundData)
        {
            throw new InvalidSoundFileException("Missing 'data' chunk.");
        }

        return Decode(fmt, sampleData);
    }

    /// <summary>Writes <paramref name="clip"/> as 16-bit PCM. Used by the asset generator.</summary>
    public static void Write16BitPcm(Stream output, SoundClip clip)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(clip);

        int dataBytes = clip.Samples.Length * 2;
        Span<byte> header = stackalloc byte[44];
        "RIFF"u8.CopyTo(header);
        BinaryPrimitives.WriteInt32LittleEndian(header[4..], 36 + dataBytes);
        "WAVE"u8.CopyTo(header[8..]);
        "fmt "u8.CopyTo(header[12..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[16..], 16);
        BinaryPrimitives.WriteInt16LittleEndian(header[20..], (short)FormatPcm);
        BinaryPrimitives.WriteInt16LittleEndian(header[22..], (short)clip.Channels);
        BinaryPrimitives.WriteInt32LittleEndian(header[24..], clip.SampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(header[28..], clip.SampleRate * clip.Channels * 2);
        BinaryPrimitives.WriteInt16LittleEndian(header[32..], (short)(clip.Channels * 2));
        BinaryPrimitives.WriteInt16LittleEndian(header[34..], 16);
        "data"u8.CopyTo(header[36..]);
        BinaryPrimitives.WriteInt32LittleEndian(header[40..], dataBytes);
        output.Write(header);

        byte[] body = new byte[dataBytes];
        for (int i = 0; i < clip.Samples.Length; i++)
        {
            float clamped = Math.Clamp(clip.Samples[i], -1f, 1f);
            short value = (short)MathF.Round(clamped * short.MaxValue);
            BinaryPrimitives.WriteInt16LittleEndian(body.AsSpan(i * 2), value);
        }

        output.Write(body);
    }

    private readonly record struct WaveFormatInfo(ushort Encoding, int Channels, int SampleRate, int BitsPerSample, int BlockAlign);

    private static WaveFormatInfo ParseFormat(ReadOnlySpan<byte> body)
    {
        if (body.Length < 16)
        {
            throw new InvalidSoundFileException("'fmt ' chunk is too short.");
        }

        ushort encoding = BinaryPrimitives.ReadUInt16LittleEndian(body);
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(body[2..]);
        int sampleRate = BinaryPrimitives.ReadInt32LittleEndian(body[4..]);
        int blockAlign = BinaryPrimitives.ReadUInt16LittleEndian(body[12..]);
        int bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(body[14..]);

        if (encoding == FormatExtensible)
        {
            // WAVEFORMATEXTENSIBLE: the first two bytes of the SubFormat GUID hold the real encoding.
            if (body.Length < 40)
            {
                throw new InvalidSoundFileException("Extensible 'fmt ' chunk is too short.");
            }

            encoding = BinaryPrimitives.ReadUInt16LittleEndian(body[24..]);
        }

        if (channels is not (1 or 2))
        {
            throw new InvalidSoundFileException($"Only mono or stereo files are supported (found {channels} channels).");
        }

        if (sampleRate is < 8000 or > 192000)
        {
            throw new InvalidSoundFileException($"Unsupported sample rate {sampleRate} Hz.");
        }

        bool supported = (encoding == FormatPcm && bitsPerSample is 16 or 24)
            || (encoding == FormatIeeeFloat && bitsPerSample == 32);
        if (!supported)
        {
            throw new InvalidSoundFileException("Only 16-bit PCM, 24-bit PCM or 32-bit float WAV files are supported.");
        }

        if (blockAlign != channels * bitsPerSample / 8)
        {
            throw new InvalidSoundFileException("Inconsistent block alignment.");
        }

        return new WaveFormatInfo(encoding, channels, sampleRate, bitsPerSample, blockAlign);
    }

    private static SoundClip Decode(WaveFormatInfo format, ReadOnlySpan<byte> data)
    {
        int frameCount = data.Length / format.BlockAlign;
        if (frameCount == 0)
        {
            throw new InvalidSoundFileException("The file contains no audio.");
        }

        if (frameCount > MaxDuration.TotalSeconds * format.SampleRate)
        {
            throw new InvalidSoundFileException($"Sounds must be {MaxDuration.TotalSeconds:0} seconds or shorter.");
        }

        int sampleCount = frameCount * format.Channels;
        float[] samples = new float[sampleCount];
        int bytesPerSample = format.BitsPerSample / 8;
        for (int i = 0; i < sampleCount; i++)
        {
            ReadOnlySpan<byte> s = data.Slice(i * bytesPerSample, bytesPerSample);
            samples[i] = format.BitsPerSample switch
            {
                16 => BinaryPrimitives.ReadInt16LittleEndian(s) / 32768f,
                24 => ((s[0] | (s[1] << 8) | (s[2] << 16)) << 8 >> 8) / 8388608f,
                _ => SanitizeFloat(BinaryPrimitives.ReadSingleLittleEndian(s)),
            };
        }

        return new SoundClip(samples, format.Channels, format.SampleRate);
    }

    /// <summary>Rejects NaN/infinity and out-of-range float samples that could damage hearing or speakers.</summary>
    private static float SanitizeFloat(float value) => float.IsFinite(value) ? Math.Clamp(value, -1f, 1f) : 0f;
}
