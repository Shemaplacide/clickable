using System.Diagnostics;

namespace Clickable.Core.Audio;

/// <summary>
/// High-resolution monotonic milliseconds shared by the keyboard hook, the dispatcher and the mixer,
/// so that "how old is this key event?" can be answered consistently across threads.
/// </summary>
public static class MonotonicClock
{
    private static readonly double TicksToMs = 1000.0 / Stopwatch.Frequency;

    /// <summary>Milliseconds since an arbitrary fixed point. Cheap enough to call inside the keyboard hook.</summary>
    public static long NowMs => (long)(Stopwatch.GetTimestamp() * TicksToMs);
}
