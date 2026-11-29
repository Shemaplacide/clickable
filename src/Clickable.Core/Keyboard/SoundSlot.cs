using System;

namespace Clickable.Core.Keyboard;

/// <summary>
/// A named sound inside a profile. Slots are slightly finer-grained than <see cref="KeyCategory"/>:
/// Caps Lock has separate "on" and "off" cues, and "other keys" reuse the typing sound.
/// </summary>
public enum SoundSlot
{
    Typing,
    Enter,
    Space,
    Backspace,
    Delete,
    Tab,
    Escape,
    CapsLockOn,
    CapsLockOff,
    Shift,
    Ctrl,
    Alt,
    Windows,
    ArrowUp,
    ArrowDown,
    ArrowLeft,
    ArrowRight,
}

/// <summary>Helpers that relate slots to the category the user configures.</summary>
public static class SoundSlots
{
    /// <summary>The category whose volume and mute settings apply to <paramref name="slot"/>.</summary>
    public static KeyCategory CategoryOf(SoundSlot slot) => slot switch
    {
        SoundSlot.CapsLockOn or SoundSlot.CapsLockOff => KeyCategory.CapsLock,
        _ => Enum.Parse<KeyCategory>(slot.ToString()),
    };

    /// <summary>The slot to play for a preview of <paramref name="category"/>.</summary>
    public static SoundSlot PreviewSlotOf(KeyCategory category) => category switch
    {
        KeyCategory.CapsLock => SoundSlot.CapsLockOn,
        KeyCategory.OtherKeys => SoundSlot.Typing,
        _ => Enum.Parse<SoundSlot>(category.ToString()),
    };
}
