using System.Collections.Generic;

namespace Clickable.Core.Keyboard;

/// <summary>What a raw key-down/key-up means once held-key state is taken into account.</summary>
public enum KeyTransition
{
    /// <summary>The key went down and was not already held.</summary>
    FirstPress,
    /// <summary>Windows auto-repeat while the key stays held.</summary>
    Repeat,
    /// <summary>The key was released.</summary>
    Release,
}

/// <summary>
/// Distinguishes first presses from auto-repeats. The low-level hook does not report repeats directly,
/// so we remember which keys are currently held.
/// </summary>
/// <remarks>
/// <para>Not thread-safe: used only by the single key-dispatch thread.</para>
/// <para>
/// Stuck-key protection: a key-up can be missed (Ctrl+Alt+Del, the lock screen, sleep, a UAC prompt or an
/// elevated window taking focus). A held key that has produced no event for <see cref="StaleAfterMs"/> is
/// treated as released, because a really-held key auto-repeats every ~33–500 ms. <see cref="Reset"/> is also
/// called on session lock/unlock and resume from sleep.
/// </para>
/// </remarks>
public sealed class RepeatFilter
{
    /// <summary>Longer than the slowest Windows keyboard repeat delay (1 s) plus scheduling slack.</summary>
    public const long StaleAfterMs = 1500;

    private readonly Dictionary<int, long> _lastSeenByKey = new();

    /// <summary>Number of keys currently considered held (for tests and diagnostics).</summary>
    public int HeldKeyCount => _lastSeenByKey.Count;

    public KeyTransition Observe(int virtualKey, bool isKeyDown, long nowMs)
    {
        if (!isKeyDown)
        {
            _lastSeenByKey.Remove(virtualKey);
            return KeyTransition.Release;
        }

        bool wasHeld = _lastSeenByKey.TryGetValue(virtualKey, out long lastSeenMs)
            && nowMs - lastSeenMs < StaleAfterMs;
        _lastSeenByKey[virtualKey] = nowMs;
        return wasHeld ? KeyTransition.Repeat : KeyTransition.FirstPress;
    }

    /// <summary>Forgets all held keys, e.g. after the session was locked or the PC resumed.</summary>
    public void Reset() => _lastSeenByKey.Clear();
}
