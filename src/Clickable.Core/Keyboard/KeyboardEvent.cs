namespace Clickable.Core.Keyboard;

/// <summary>
/// One keyboard transition as observed by the system-wide hook. It deliberately contains no character,
/// text, or window information: only what is needed to choose a sound.
/// </summary>
/// <param name="VirtualKey">Windows virtual-key code.</param>
/// <param name="ScanCode">Hardware scan code (needed only to recognise the AltGr pseudo-Ctrl).</param>
/// <param name="IsKeyDown">True for a press (including auto-repeat), false for a release.</param>
/// <param name="IsInjected">True when the event was synthesised by software (SendInput, remapping tools).</param>
/// <param name="CapsLockToggledOn">Caps Lock toggle state as reported when the event was observed.</param>
/// <param name="TimestampMs">Monotonic milliseconds when the hook observed the event.</param>
public readonly record struct KeyboardEvent(
    int VirtualKey,
    int ScanCode,
    bool IsKeyDown,
    bool IsInjected,
    bool CapsLockToggledOn,
    long TimestampMs);
