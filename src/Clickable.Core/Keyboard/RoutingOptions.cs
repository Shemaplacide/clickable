using System.Collections.Generic;

namespace Clickable.Core.Keyboard;

/// <summary>When a key sound plays.</summary>
public enum PlayOnMode
{
    KeyDown,
    KeyUp,
}

/// <summary>What happens while a non-modifier key is held and Windows auto-repeats it.</summary>
public enum RepeatMode
{
    /// <summary>Only the first press makes a sound.</summary>
    Off,
    /// <summary>Repeats play quieter and at most every <see cref="KeySoundRouter.ThrottledRepeatIntervalMs"/>.</summary>
    Throttled,
    /// <summary>Every auto-repeat plays (slightly quieter than a real press).</summary>
    Every,
}

/// <summary>Volume and mute for one <see cref="KeyCategory"/>.</summary>
/// <param name="Volume">0.0 (silent) to 1.0 (full sample level).</param>
public readonly record struct CategoryLevel(double Volume, bool Muted)
{
    public bool IsAudible => !Muted && Volume > 0;
}

/// <summary>
/// Immutable snapshot of the settings the router needs. The UI publishes a new instance whenever a setting
/// changes; the dispatch thread swaps it in atomically, so no locks are needed on the hot path.
/// </summary>
public sealed record RoutingOptions(
    bool SoundsEnabled,
    PlayOnMode PlayOn,
    RepeatMode Repeat,
    bool PlayInjectedKeys,
    IReadOnlyDictionary<KeyCategory, CategoryLevel> Levels)
{
    public CategoryLevel LevelOf(KeyCategory category) =>
        Levels.TryGetValue(category, out CategoryLevel level) ? level : new CategoryLevel(1.0, false);
}
