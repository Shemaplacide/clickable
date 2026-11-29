using System.Collections.Generic;

namespace Clickable.Core.Keyboard;

/// <summary>A decision to play one sound.</summary>
/// <param name="Slot">Which sound in the active profile to play.</param>
/// <param name="Category">The user-facing category (for test-area highlighting).</param>
/// <param name="Gain">Linear gain from category volume and repeat attenuation (master volume is applied later).</param>
/// <param name="EventTimestampMs">When the hook observed the key, used to discard stale requests.</param>
public readonly record struct SoundRequest(SoundSlot Slot, KeyCategory Category, float Gain, long EventTimestampMs);

/// <summary>
/// Turns raw keyboard events into sound requests. This is the single place that decides
/// <em>whether</em> a key makes a sound; the audio engine only decides <em>how</em>.
/// </summary>
/// <remarks>Not thread-safe: owned by the key-dispatch thread. Options may be replaced from any thread.</remarks>
public sealed class KeySoundRouter
{
    public const long ThrottledRepeatIntervalMs = 100;
    internal const float ThrottledRepeatGain = 0.6f;
    internal const float EveryRepeatGain = 0.75f;

    private readonly RepeatFilter _repeatFilter = new();
    private readonly Dictionary<int, long> _lastRepeatSoundMsByKey = new();
    private volatile RoutingOptions _options;

    public KeySoundRouter(RoutingOptions options) => _options = options;

    public RoutingOptions Options
    {
        get => _options;
        set => _options = value;
    }

    /// <summary>Forgets held keys; call after lock/unlock, resume, or when the hook is reinstalled.</summary>
    public void ResetKeyState()
    {
        _repeatFilter.Reset();
        _lastRepeatSoundMsByKey.Clear();
    }

    /// <summary>Decides whether <paramref name="keyEvent"/> should produce a sound.</summary>
    public bool TryRoute(in KeyboardEvent keyEvent, out SoundRequest request)
    {
        request = default;
        RoutingOptions options = _options;

        if (KeyClassifier.IsAltGrFakeControl(keyEvent.VirtualKey, keyEvent.ScanCode))
        {
            return false;
        }

        if (keyEvent.IsInjected && !options.PlayInjectedKeys)
        {
            return false;
        }

        // Held-key state is tracked even while paused or muted, so that resuming mid-hold does not
        // mistake an auto-repeat for a fresh press.
        KeyTransition transition = _repeatFilter.Observe(keyEvent.VirtualKey, keyEvent.IsKeyDown, keyEvent.TimestampMs);
        if (transition == KeyTransition.Release)
        {
            _lastRepeatSoundMsByKey.Remove(keyEvent.VirtualKey);
        }

        if (!options.SoundsEnabled || KeyClassifier.Classify(keyEvent.VirtualKey) is not KeyCategory category)
        {
            return false;
        }

        CategoryLevel level = options.LevelOf(category);
        if (!level.IsAudible)
        {
            return false;
        }

        float? transitionGain = GainForTransition(options, category, transition, keyEvent);
        if (transitionGain is not float gain)
        {
            return false;
        }

        SoundSlot slot = SlotFor(category, keyEvent);
        request = new SoundRequest(slot, category, (float)level.Volume * gain, keyEvent.TimestampMs);
        return true;
    }

    /// <summary>Returns the repeat-dependent gain, or null when this transition should be silent.</summary>
    private float? GainForTransition(RoutingOptions options, KeyCategory category, KeyTransition transition, in KeyboardEvent keyEvent)
    {
        if (options.PlayOn == PlayOnMode.KeyUp)
        {
            return transition == KeyTransition.Release ? 1f : null;
        }

        switch (transition)
        {
            case KeyTransition.FirstPress:
                return 1f;
            case KeyTransition.Release:
                return null;
        }

        // Auto-repeat while held.
        if (KeyClassifier.SuppressesRepeats(category))
        {
            return null;
        }

        switch (options.Repeat)
        {
            case RepeatMode.Every:
                return EveryRepeatGain;
            case RepeatMode.Throttled:
                long now = keyEvent.TimestampMs;
                if (_lastRepeatSoundMsByKey.TryGetValue(keyEvent.VirtualKey, out long last) && now - last < ThrottledRepeatIntervalMs)
                {
                    return null;
                }

                _lastRepeatSoundMsByKey[keyEvent.VirtualKey] = now;
                return ThrottledRepeatGain;
            default:
                return null;
        }
    }

    private static SoundSlot SlotFor(KeyCategory category, in KeyboardEvent keyEvent)
    {
        if (category != KeyCategory.CapsLock)
        {
            return SoundSlots.PreviewSlotOf(category);
        }

        // The hook sees Caps Lock before Windows flips the toggle, so on key-down the new state is the
        // opposite of what was reported. On key-up the toggle has already flipped.
        bool turnsOn = keyEvent.IsKeyDown ? !keyEvent.CapsLockToggledOn : keyEvent.CapsLockToggledOn;
        return turnsOn ? SoundSlot.CapsLockOn : SoundSlot.CapsLockOff;
    }
}
