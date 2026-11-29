using Clickable.Core.Shortcuts;

namespace Clickable.Core.Tests.Shortcuts;

public class HotkeyGestureTests
{
    [Theory]
    [InlineData("Ctrl+Alt+Shift+K", "Ctrl+Alt+Shift+K")]
    [InlineData("shift + ctrl + f9", "Ctrl+Shift+F9")]
    [InlineData("Win+Alt+P", "Alt+Win+P")]
    [InlineData("Control+Pause", "Ctrl+Pause")]
    public void Parses_and_formats_canonically(string input, string expected)
    {
        Assert.Null(HotkeyGesture.TryParse(input, out HotkeyGesture? gesture));
        Assert.Equal(expected, gesture!.ToString());
    }

    [Theory]
    [InlineData("K")] // no modifier
    [InlineData("Shift+K")] // Shift alone would block typing capitals
    [InlineData("Ctrl+Alt")] // no key
    [InlineData("Ctrl+Alt+Delete")] // reserved
    [InlineData("Win+L")] // reserved
    [InlineData("Ctrl+Banana")] // unknown key
    [InlineData("Ctrl+K+J")] // two keys
    [InlineData("")]
    public void Rejects_unusable_shortcuts_with_a_reason(string input)
    {
        string? error = HotkeyGesture.TryParse(input, out HotkeyGesture? gesture);
        Assert.NotNull(error);
        Assert.Null(gesture);
    }

    [Fact]
    public void Modifier_values_match_win32_constants()
    {
        Assert.Equal(1, (int)HotkeyModifiers.Alt);
        Assert.Equal(2, (int)HotkeyModifiers.Ctrl);
        Assert.Equal(4, (int)HotkeyModifiers.Shift);
        Assert.Equal(8, (int)HotkeyModifiers.Win);
    }

    [Fact]
    public void Create_from_captured_key_press()
    {
        Assert.Null(HotkeyGesture.TryCreate(HotkeyModifiers.Ctrl | HotkeyModifiers.Alt, 'M', out HotkeyGesture? gesture));
        Assert.Equal("Ctrl+Alt+M", gesture!.ToString());
        Assert.NotNull(HotkeyGesture.TryCreate(HotkeyModifiers.Ctrl, 0xA0, out _)); // Shift is not a main key
    }

    [Fact]
    public void Default_shortcut_is_valid()
    {
        Assert.Null(HotkeyGesture.Default.Validate());
    }
}
