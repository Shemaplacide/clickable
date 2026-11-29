namespace Clickable.Core.Keyboard;

/// <summary>Maps a Windows virtual-key code to the sound category it should play.</summary>
public static class KeyClassifier
{
    /// <summary>
    /// Returns the category for <paramref name="virtualKey"/>, or <c>null</c> when the key should be silent
    /// (media/volume/browser keys, IME packets, and anything Windows does not map to a physical key).
    /// </summary>
    public static KeyCategory? Classify(int virtualKey) => virtualKey switch
    {
        VirtualKeys.Enter => KeyCategory.Enter,
        VirtualKeys.Space => KeyCategory.Space,
        VirtualKeys.Backspace => KeyCategory.Backspace,
        VirtualKeys.Delete => KeyCategory.Delete,
        VirtualKeys.Tab => KeyCategory.Tab,
        VirtualKeys.Escape => KeyCategory.Escape,
        VirtualKeys.CapsLock => KeyCategory.CapsLock,

        VirtualKeys.Shift or VirtualKeys.LeftShift or VirtualKeys.RightShift => KeyCategory.Shift,
        VirtualKeys.Control or VirtualKeys.LeftControl or VirtualKeys.RightControl => KeyCategory.Ctrl,
        VirtualKeys.Menu or VirtualKeys.LeftMenu or VirtualKeys.RightMenu => KeyCategory.Alt,
        VirtualKeys.LeftWindows or VirtualKeys.RightWindows => KeyCategory.Windows,

        VirtualKeys.Up => KeyCategory.ArrowUp,
        VirtualKeys.Down => KeyCategory.ArrowDown,
        VirtualKeys.Left => KeyCategory.ArrowLeft,
        VirtualKeys.Right => KeyCategory.ArrowRight,

        >= VirtualKeys.A and <= VirtualKeys.Z => KeyCategory.Typing,
        >= VirtualKeys.Digit0 and <= VirtualKeys.Digit9 => KeyCategory.Typing,
        >= VirtualKeys.NumPad0 and <= VirtualKeys.Divide => KeyCategory.Typing,
        >= VirtualKeys.Oem1 and <= VirtualKeys.Oem3 => KeyCategory.Typing,
        >= VirtualKeys.Oem4 and <= VirtualKeys.Oem8 => KeyCategory.Typing,
        VirtualKeys.Oem102 => KeyCategory.Typing,

        >= VirtualKeys.F1 and <= VirtualKeys.F24 => KeyCategory.OtherKeys,
        >= VirtualKeys.PageUp and <= VirtualKeys.Home => KeyCategory.OtherKeys,
        VirtualKeys.Insert or VirtualKeys.PrintScreen or VirtualKeys.Pause or VirtualKeys.Clear
            or VirtualKeys.Apps or VirtualKeys.NumLock or VirtualKeys.ScrollLock => KeyCategory.OtherKeys,

        _ => null,
    };

    /// <summary>
    /// Modifier keys (and Caps Lock) never play repeat sounds while held: Windows auto-repeats them,
    /// but a stream of Shift clicks while typing capitals would be distracting.
    /// </summary>
    public static bool SuppressesRepeats(KeyCategory category) => category is
        KeyCategory.Shift or KeyCategory.Ctrl or KeyCategory.Alt or KeyCategory.Windows or KeyCategory.CapsLock;

    /// <summary>True for the synthetic Left Ctrl that Windows sends as part of an AltGr press.</summary>
    public static bool IsAltGrFakeControl(int virtualKey, int scanCode) =>
        virtualKey == VirtualKeys.LeftControl && scanCode == VirtualKeys.AltGrFakeControlScanCode;
}
