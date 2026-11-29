namespace Clickable.Core.Keyboard;

/// <summary>
/// Windows virtual-key codes used by the classifier.
/// Source: https://learn.microsoft.com/windows/win32/inputdev/virtual-key-codes
/// </summary>
/// <remarks>Kept here (not in the Windows app) so classification can be unit-tested on any OS.</remarks>
public static class VirtualKeys
{
    public const int Backspace = 0x08;
    public const int Tab = 0x09;
    public const int Clear = 0x0C;
    public const int Enter = 0x0D;
    public const int Shift = 0x10;
    public const int Control = 0x11;
    public const int Menu = 0x12; // Alt
    public const int Pause = 0x13;
    public const int CapsLock = 0x14;
    public const int Escape = 0x1B;
    public const int Space = 0x20;
    public const int PageUp = 0x21;
    public const int PageDown = 0x22;
    public const int End = 0x23;
    public const int Home = 0x24;
    public const int Left = 0x25;
    public const int Up = 0x26;
    public const int Right = 0x27;
    public const int Down = 0x28;
    public const int PrintScreen = 0x2C;
    public const int Insert = 0x2D;
    public const int Delete = 0x2E;
    public const int Digit0 = 0x30;
    public const int Digit9 = 0x39;
    public const int A = 0x41;
    public const int Z = 0x5A;
    public const int LeftWindows = 0x5B;
    public const int RightWindows = 0x5C;
    public const int Apps = 0x5D; // Context-menu key
    public const int NumPad0 = 0x60;
    public const int Divide = 0x6F; // Last numeric-keypad operator key
    public const int F1 = 0x70;
    public const int F24 = 0x87;
    public const int NumLock = 0x90;
    public const int ScrollLock = 0x91;
    public const int LeftShift = 0xA0;
    public const int RightShift = 0xA1;
    public const int LeftControl = 0xA2;
    public const int RightControl = 0xA3;
    public const int LeftMenu = 0xA4;
    public const int RightMenu = 0xA5;
    public const int Oem1 = 0xBA; // ;:  (first OEM punctuation key)
    public const int Oem3 = 0xC0; // `~
    public const int Oem4 = 0xDB; // [{
    public const int Oem8 = 0xDF;
    public const int Oem102 = 0xE2; // <> on ISO keyboards
    public const int Packet = 0xE7; // Unicode characters injected by input methods

    /// <summary>
    /// When AltGr is pressed, Windows reports a synthetic Left Ctrl with this scan code before Right Alt.
    /// It is not a real Ctrl press, so it must not produce a Ctrl sound.
    /// </summary>
    public const int AltGrFakeControlScanCode = 0x21D;
}
