namespace Clickable.Core.Keyboard;

/// <summary>
/// The groups of keys a user can configure (volume, mute, preview). Each category maps to one
/// or more <see cref="SoundSlot"/>s in a sound profile.
/// </summary>
/// <remarks>
/// The numeric values are not persisted; settings store categories by name, so the order can change freely.
/// </remarks>
public enum KeyCategory
{
    Typing,
    Enter,
    Space,
    Backspace,
    Delete,
    Tab,
    Escape,
    CapsLock,
    Shift,
    Ctrl,
    Alt,
    Windows,
    ArrowUp,
    ArrowDown,
    ArrowLeft,
    ArrowRight,
    OtherKeys,
}
