using Clickable.Core.Audio;

namespace Clickable.Core.Tests.Audio;

public class LoudnessNormalizerTests
{
    [Fact]
    public void Quiet_and_loud_clips_end_up_at_similar_level()
    {
        SoundClip quiet = LoudnessNormalizer.Normalize(TestClips.Sine(500, 0.05, 0.02f));
        SoundClip loud = LoudnessNormalizer.Normalize(TestClips.Sine(500, 0.05, 0.9f));

        Assert.Equal(LoudnessNormalizer.LoudestWindowRms(quiet), LoudnessNormalizer.LoudestWindowRms(loud), 3);
    }

    [Fact]
    public void Peak_never_exceeds_ceiling()
    {
        // A single spike has tiny RMS; normalising RMS alone would push the peak far above full scale.
        float[] samples = new float[4800];
        samples[10] = 0.3f;
        SoundClip normalized = LoudnessNormalizer.Normalize(new SoundClip(samples, 1, 48000));
        Assert.True(LoudnessNormalizer.Peak(normalized) <= LoudnessNormalizer.PeakCeiling + 1e-5f);
    }

    [Fact]
    public void Silence_is_left_unchanged()
    {
        SoundClip silence = TestClips.Constant(0f, 480);
        Assert.Same(silence, LoudnessNormalizer.Normalize(silence));
    }
}
