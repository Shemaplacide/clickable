using System;
using Clickable.Core.Audio;

namespace Clickable.Core.Tests.Audio;

public class VoiceMixerTests
{
    private long _now = 1000;

    private VoiceMixer CreateMixer(int channels = 2) => new(48000, channels, () => _now);

    [Fact]
    public void Single_voice_is_mixed_into_both_channels()
    {
        VoiceMixer mixer = CreateMixer();
        mixer.TryStart(TestClips.Constant(0.25f, 100), gain: 1, pitch: 1, pan: 0, _now);

        float[] buffer = new float[64];
        mixer.Read(buffer);

        Assert.Equal(0.25f, buffer[0], 4);
        Assert.Equal(0.25f, buffer[1], 4);
        Assert.Equal(1, mixer.ActiveVoiceCount);
    }

    [Fact]
    public void Voice_ends_after_clip_finishes()
    {
        VoiceMixer mixer = CreateMixer();
        mixer.TryStart(TestClips.Constant(0.25f, 10), 1, 1, 0, _now);
        float[] buffer = new float[64];
        mixer.Read(buffer);

        Assert.Equal(0f, buffer[30]);
        Assert.Equal(0, mixer.ActiveVoiceCount);
    }

    [Fact]
    public void Many_overlapping_voices_never_exceed_full_scale()
    {
        VoiceMixer mixer = CreateMixer();
        for (int i = 0; i < 30; i++)
        {
            mixer.TryStart(TestClips.Constant(0.9f, 4800), 1, 1, 0, _now);
        }

        float[] buffer = new float[2048];
        mixer.Read(buffer);

        foreach (float sample in buffer)
        {
            Assert.InRange(sample, -1f, 1f);
        }

        Assert.True(mixer.Statistics.LimitedSamples > 0);
    }

    [Fact]
    public void Simultaneous_voices_are_bounded()
    {
        VoiceMixer mixer = CreateMixer();
        for (int i = 0; i < VoiceMixer.MaxVoices * 2; i++)
        {
            mixer.TryStart(TestClips.Constant(0.01f, 48000), 1, 1, 0, _now);
            mixer.Read(new float[64]);
        }

        Assert.True(mixer.ActiveVoiceCount <= VoiceMixer.MaxVoices + 4);
        Assert.Equal(VoiceMixer.MaxVoices, mixer.Statistics.Stolen);

        // Once the stolen voices finish fading, exactly MaxVoices remain.
        mixer.Read(new float[2048]);
        Assert.Equal(VoiceMixer.MaxVoices, mixer.ActiveVoiceCount);
    }

    [Fact]
    public void Stale_requests_are_discarded_instead_of_played_late()
    {
        VoiceMixer mixer = CreateMixer();
        mixer.TryStart(TestClips.Constant(0.5f, 100), 1, 1, 0, requestTimestampMs: _now);
        _now += VoiceMixer.MaxStartDelayMs + 50; // e.g. the device was busy

        float[] buffer = new float[64];
        mixer.Read(buffer);

        Assert.Equal(0f, buffer[0]);
        Assert.Equal(1, mixer.Statistics.DroppedStale);
    }

    [Fact]
    public void Pending_queue_is_bounded()
    {
        VoiceMixer mixer = CreateMixer();
        int accepted = 0;
        for (int i = 0; i < VoiceMixer.PendingCapacity + 10; i++)
        {
            if (mixer.TryStart(TestClips.Constant(0.1f, 10), 1, 1, 0, _now))
            {
                accepted++;
            }
        }

        Assert.Equal(VoiceMixer.PendingCapacity, accepted);
        Assert.Equal(10, mixer.Statistics.DroppedOverflow);
    }

    [Fact]
    public void Stop_all_fades_out_quickly_and_clears_queue()
    {
        VoiceMixer mixer = CreateMixer();
        mixer.TryStart(TestClips.Constant(0.5f, 48000), 1, 1, 0, _now);
        mixer.Read(new float[64]);
        mixer.TryStart(TestClips.Constant(0.5f, 48000), 1, 1, 0, _now);

        mixer.StopAll();
        float[] buffer = new float[1024]; // 512 frames > 3 ms fade
        mixer.Read(buffer);

        Assert.True(buffer[0] > 0f && buffer[0] <= 0.5f); // fading, not cut abruptly
        Assert.Equal(0f, buffer[^1]);
        Assert.Equal(0, mixer.ActiveVoiceCount);
    }

    [Fact]
    public void Master_gain_scales_output_and_is_clamped()
    {
        VoiceMixer mixer = CreateMixer();
        mixer.MasterGain = 0.5f;
        mixer.TryStart(TestClips.Constant(0.4f, 100), 1, 1, 0, _now);
        float[] buffer = new float[8];
        mixer.Read(buffer);
        Assert.Equal(0.2f, buffer[0], 4);

        mixer.MasterGain = 5f;
        Assert.Equal(1f, mixer.MasterGain);
    }

    [Fact]
    public void Pan_moves_mono_sound_between_channels()
    {
        VoiceMixer mixer = CreateMixer();
        mixer.TryStart(TestClips.Constant(0.4f, 100), 1, 1, pan: -1f, _now);
        float[] buffer = new float[8];
        mixer.Read(buffer);
        Assert.Equal(0.4f, buffer[0], 4);
        Assert.Equal(0f, buffer[1], 4);
    }

    [Fact]
    public void Mono_output_device_receives_downmix()
    {
        VoiceMixer mixer = CreateMixer(channels: 1);
        mixer.TryStart(TestClips.Constant(0.4f, 100), 1, 1, 0, _now);
        float[] buffer = new float[8];
        mixer.Read(buffer);
        Assert.Equal(0.4f, buffer[0], 4);
    }

    [Fact]
    public void Clip_at_different_sample_rate_plays_for_correct_duration()
    {
        VoiceMixer mixer = CreateMixer(channels: 1);
        mixer.TryStart(TestClips.Constant(0.3f, 441, rate: 44100), 1, 1, 0, _now); // 10 ms
        float[] buffer = new float[960]; // 20 ms at 48 kHz
        mixer.Read(buffer);

        int audible = Array.FindLastIndex(buffer, s => s != 0f) + 1;
        Assert.InRange(audible, 475, 485); // ~480 frames = 10 ms
    }

    [Fact]
    public void Soft_limiter_is_continuous_and_below_one()
    {
        Assert.Equal(VoiceMixer.LimiterThreshold, VoiceMixer.SoftLimit(VoiceMixer.LimiterThreshold), 5);
        Assert.True(VoiceMixer.SoftLimit(1.5f) < 1f);
        Assert.True(VoiceMixer.SoftLimit(100f) <= 1f);
        Assert.True(VoiceMixer.SoftLimit(0.9f) > VoiceMixer.SoftLimit(0.85f));
    }
}
