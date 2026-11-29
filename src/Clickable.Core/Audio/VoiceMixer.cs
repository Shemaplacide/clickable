using System;
using System.Collections.Concurrent;
using System.Threading;

namespace Clickable.Core.Audio;

/// <summary>
/// Mixes short overlapping sounds into a float output buffer. This is the only code that runs on the
/// real-time audio thread, so it never allocates, never blocks and never waits for other threads.
/// </summary>
/// <remarks>
/// <para><b>Threading.</b> <see cref="TryStart"/> and <see cref="StopAll"/> may be called from any thread; they
/// only enqueue requests. <see cref="Read"/> is called by the audio device thread and is the sole owner of the
/// voice array.</para>
/// <para><b>Bounded work.</b> At most <see cref="MaxVoices"/> sounds play at once (the oldest is faded out to
/// make room) and at most <see cref="PendingCapacity"/> requests wait between audio callbacks. Requests older
/// than <see cref="MaxStartDelayMs"/> are discarded rather than played late, so fast typing or a stalled device
/// can never build an audio backlog.</para>
/// <para><b>Clipping.</b> The sum is scaled by the master gain and passed through a soft limiter, so the output
/// never exceeds full scale even when many clicks coincide.</para>
/// </remarks>
public sealed class VoiceMixer
{
    public const int MaxVoices = 10;
    public const int PendingCapacity = 32;
    public const long MaxStartDelayMs = 120;

    /// <summary>Samples above this level are compressed smoothly towards (but never reaching) 1.0.</summary>
    internal const float LimiterThreshold = 0.8f;

    private const int ExtraFadeSlots = 4;
    private const double FadeSeconds = 0.003;

    private readonly Voice[] _voices = new Voice[MaxVoices + ExtraFadeSlots];
    private readonly ConcurrentQueue<PendingVoice> _pending = new();
    private readonly Func<long> _clockMs;
    private readonly int _fadeFrames;
    private int _pendingCount;
    private int _stopGeneration;
    private int _handledStopGeneration;
    private long _startOrder;
    private float _masterGain = 1f;

    private long _started;
    private long _droppedStale;
    private long _droppedOverflow;
    private long _stolen;
    private long _limitedSamples;

    public VoiceMixer(int sampleRate, int channels, Func<long>? clockMs = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sampleRate, 8000);
        ArgumentOutOfRangeException.ThrowIfLessThan(channels, 1);
        SampleRate = sampleRate;
        Channels = channels;
        _clockMs = clockMs ?? (() => MonotonicClock.NowMs);
        _fadeFrames = Math.Max(1, (int)(sampleRate * FadeSeconds));
    }

    public int SampleRate { get; }

    public int Channels { get; }

    /// <summary>Master volume, 0–1. Safe to change from any thread.</summary>
    public float MasterGain
    {
        get => Volatile.Read(ref _masterGain);
        set => Volatile.Write(ref _masterGain, Math.Clamp(value, 0f, 1f));
    }

    /// <summary>Counters for diagnostics and tests. Values are approximate while audio is running.</summary>
    public MixerStatistics Statistics => new(
        Interlocked.Read(ref _started),
        Interlocked.Read(ref _droppedStale),
        Interlocked.Read(ref _droppedOverflow),
        Interlocked.Read(ref _stolen),
        Interlocked.Read(ref _limitedSamples));

    /// <summary>Number of voices currently sounding. Only meaningful on the audio thread or in tests.</summary>
    public int ActiveVoiceCount
    {
        get
        {
            int count = 0;
            foreach (Voice v in _voices)
            {
                if (v.Clip is not null)
                {
                    count++;
                }
            }

            return count;
        }
    }

    /// <summary>Queues a sound to start at the next audio callback.</summary>
    /// <param name="clip">The sound.</param>
    /// <param name="gain">Linear gain (category volume × variation).</param>
    /// <param name="pitch">Playback-rate multiplier, e.g. 1.02 for 2% higher.</param>
    /// <param name="pan">-1 (left) to +1 (right) for mono clips; ignored for stereo clips.</param>
    /// <param name="requestTimestampMs"><see cref="MonotonicClock"/> time of the key event.</param>
    /// <returns>False if the request was dropped because too many are already waiting.</returns>
    public bool TryStart(SoundClip clip, float gain, float pitch, float pan, long requestTimestampMs)
    {
        ArgumentNullException.ThrowIfNull(clip);
        if (Interlocked.Increment(ref _pendingCount) > PendingCapacity)
        {
            Interlocked.Decrement(ref _pendingCount);
            Interlocked.Increment(ref _droppedOverflow);
            return false;
        }

        _pending.Enqueue(new PendingVoice(clip, gain, pitch, Math.Clamp(pan, -1f, 1f), requestTimestampMs));
        return true;
    }

    /// <summary>Fades out everything playing and discards queued sounds (used for pause and exit).</summary>
    public void StopAll() => Interlocked.Increment(ref _stopGeneration);

    /// <summary>Fills <paramref name="buffer"/> (interleaved, <see cref="Channels"/> wide). Audio thread only.</summary>
    public int Read(Span<float> buffer)
    {
        buffer.Clear();
        HandleStopRequest();
        StartPendingVoices();

        int frames = buffer.Length / Channels;
        for (int i = 0; i < _voices.Length; i++)
        {
            if (_voices[i].Clip is not null)
            {
                MixVoice(ref _voices[i], buffer, frames);
            }
        }

        ApplyMasterGainAndLimiter(buffer);
        return buffer.Length;
    }

    private void HandleStopRequest()
    {
        int generation = Volatile.Read(ref _stopGeneration);
        if (generation == _handledStopGeneration)
        {
            return;
        }

        _handledStopGeneration = generation;
        while (_pending.TryDequeue(out _))
        {
            Interlocked.Decrement(ref _pendingCount);
        }

        for (int i = 0; i < _voices.Length; i++)
        {
            BeginFadeOut(ref _voices[i]);
        }
    }

    private void StartPendingVoices()
    {
        long now = _clockMs();
        while (_pending.TryDequeue(out PendingVoice request))
        {
            Interlocked.Decrement(ref _pendingCount);
            if (now - request.TimestampMs > MaxStartDelayMs)
            {
                Interlocked.Increment(ref _droppedStale);
                continue;
            }

            StartVoice(request);
        }
    }

    private void StartVoice(in PendingVoice request)
    {
        int sounding = 0;
        int oldest = -1;
        for (int i = 0; i < _voices.Length; i++)
        {
            ref Voice v = ref _voices[i];
            if (v.Clip is null || v.FadeRemaining >= 0)
            {
                continue;
            }

            sounding++;
            if (oldest < 0 || v.StartOrder < _voices[oldest].StartOrder)
            {
                oldest = i;
            }
        }

        if (sounding >= MaxVoices && oldest >= 0)
        {
            BeginFadeOut(ref _voices[oldest]);
            Interlocked.Increment(ref _stolen);
        }

        int slot = FindFreeSlot();
        SoundClip clip = request.Clip;
        float left = request.Gain * Math.Min(1f, 1f - request.Pan);
        float right = request.Gain * Math.Min(1f, 1f + request.Pan);
        _voices[slot] = new Voice
        {
            Clip = clip,
            Position = 0,
            Step = (double)clip.SampleRate / SampleRate * Math.Clamp(request.Pitch, 0.5f, 2f),
            GainLeft = clip.Channels == 1 ? left : request.Gain,
            GainRight = clip.Channels == 1 ? right : request.Gain,
            FadeRemaining = -1,
            StartOrder = ++_startOrder,
        };
        Interlocked.Increment(ref _started);
    }

    /// <summary>Returns an empty slot, or reuses the fading voice closest to silence.</summary>
    private int FindFreeSlot()
    {
        int quietest = 0;
        for (int i = 0; i < _voices.Length; i++)
        {
            if (_voices[i].Clip is null)
            {
                return i;
            }

            if (_voices[i].FadeRemaining >= 0 && (_voices[quietest].FadeRemaining < 0 || _voices[i].FadeRemaining < _voices[quietest].FadeRemaining))
            {
                quietest = i;
            }
        }

        return quietest;
    }

    private void BeginFadeOut(ref Voice voice)
    {
        if (voice.Clip is not null && voice.FadeRemaining < 0)
        {
            voice.FadeRemaining = _fadeFrames;
        }
    }

    private void MixVoice(ref Voice voice, Span<float> buffer, int frames)
    {
        SoundClip clip = voice.Clip!;
        float[] samples = clip.Samples;
        int clipFrames = clip.FrameCount;
        bool stereoClip = clip.Channels == 2;

        for (int frame = 0; frame < frames; frame++)
        {
            int index = (int)voice.Position;
            if (index >= clipFrames)
            {
                voice = default;
                return;
            }

            // Linear interpolation handles both pitch variation and sample-rate differences between the
            // clip and the device. Key sounds are short and band-limited, so this is transparent in practice.
            float fraction = (float)(voice.Position - index);
            int next = Math.Min(index + 1, clipFrames - 1);
            float left;
            float right;
            if (stereoClip)
            {
                left = Lerp(samples[index * 2], samples[next * 2], fraction);
                right = Lerp(samples[(index * 2) + 1], samples[(next * 2) + 1], fraction);
            }
            else
            {
                left = right = Lerp(samples[index], samples[next], fraction);
            }

            float envelope = 1f;
            if (voice.FadeRemaining >= 0)
            {
                if (voice.FadeRemaining == 0)
                {
                    voice = default;
                    return;
                }

                envelope = (float)voice.FadeRemaining / _fadeFrames;
                voice.FadeRemaining--;
            }

            left *= voice.GainLeft * envelope;
            right *= voice.GainRight * envelope;
            WriteFrame(buffer, frame, left, right);
            voice.Position += voice.Step;
        }
    }

    private void WriteFrame(Span<float> buffer, int frame, float left, float right)
    {
        int baseIndex = frame * Channels;
        if (Channels == 1)
        {
            buffer[baseIndex] += 0.5f * (left + right);
            return;
        }

        // Surround devices: key sounds go to the front left/right speakers only.
        buffer[baseIndex] += left;
        buffer[baseIndex + 1] += right;
    }

    private void ApplyMasterGainAndLimiter(Span<float> buffer)
    {
        float master = Volatile.Read(ref _masterGain);
        long limited = 0;
        for (int i = 0; i < buffer.Length; i++)
        {
            float x = buffer[i] * master;
            float magnitude = Math.Abs(x);
            if (magnitude > LimiterThreshold)
            {
                limited++;
                x = MathF.CopySign(SoftLimit(magnitude), x);
            }

            buffer[i] = x;
        }

        if (limited > 0)
        {
            Interlocked.Add(ref _limitedSamples, limited);
        }
    }

    /// <summary>Smooth knee: continuous with the linear region at the threshold, asymptotic to 1.0.</summary>
    internal static float SoftLimit(float magnitude)
    {
        const float headroom = 1f - LimiterThreshold;
        return LimiterThreshold + (headroom * MathF.Tanh((magnitude - LimiterThreshold) / headroom));
    }

    private static float Lerp(float a, float b, float t) => a + ((b - a) * t);

    private struct Voice
    {
        public SoundClip? Clip;
        public double Position;
        public double Step;
        public float GainLeft;
        public float GainRight;

        /// <summary>-1 while playing normally; otherwise frames left in the fade-out.</summary>
        public int FadeRemaining;
        public long StartOrder;
    }

    private readonly record struct PendingVoice(SoundClip Clip, float Gain, float Pitch, float Pan, long TimestampMs);
}

/// <summary>Running totals reported by <see cref="VoiceMixer"/>.</summary>
public readonly record struct MixerStatistics(long Started, long DroppedStale, long DroppedOverflow, long Stolen, long LimitedSamples);
