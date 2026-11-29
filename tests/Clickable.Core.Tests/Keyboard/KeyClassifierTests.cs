using Clickable.Core.Keyboard;

namespace Clickable.Core.Tests.Keyboard;

public class KeyClassifierTests
{
    [Theory]
    [InlineData(0x41, KeyCategory.Typing)] // A
    [InlineData(0x5A, KeyCategory.Typing)] // Z
    [InlineData(0x30, KeyCategory.Typing)] // 0
    [InlineData(0xBE, KeyCategory.Typing)] // Period
    [InlineData(0xDE, KeyCategory.Typing)] // Quote
    [InlineData(0xE2, KeyCategory.Typing)] // ISO <> key
    [InlineData(0x65, KeyCategory.Typing)] // Numpad 5
    [InlineData(0x0D, KeyCategory.Enter)]
    [InlineData(0x20, KeyCategory.Space)]
    [InlineData(0x08, KeyCategory.Backspace)]
    [InlineData(0x2E, KeyCategory.Delete)]
    [InlineData(0x09, KeyCategory.Tab)]
    [InlineData(0x1B, KeyCategory.Escape)]
    [InlineData(0x14, KeyCategory.CapsLock)]
    [InlineData(0xA0, KeyCategory.Shift)]
    [InlineData(0xA1, KeyCategory.Shift)]
    [InlineData(0xA2, KeyCategory.Ctrl)]
    [InlineData(0xA5, KeyCategory.Alt)]
    [InlineData(0x5B, KeyCategory.Windows)]
    [InlineData(0x5C, KeyCategory.Windows)]
    [InlineData(0x26, KeyCategory.ArrowUp)]
    [InlineData(0x28, KeyCategory.ArrowDown)]
    [InlineData(0x25, KeyCategory.ArrowLeft)]
    [InlineData(0x27, KeyCategory.ArrowRight)]
    [InlineData(0x70, KeyCategory.OtherKeys)] // F1
    [InlineData(0x24, KeyCategory.OtherKeys)] // Home
    public void Classify_maps_keys_to_expected_category(int virtualKey, KeyCategory expected)
    {
        Assert.Equal(expected, KeyClassifier.Classify(virtualKey));
    }

    [Theory]
    [InlineData(0xAD)] // Volume mute
    [InlineData(0xAE)] // Volume down
    [InlineData(0xB3)] // Media play/pause
    [InlineData(0xA6)] // Browser back
    [InlineData(0xE7)] // VK_PACKET (IME / injected Unicode)
    [InlineData(0xFF)] // Unassigned
    public void Classify_returns_null_for_media_and_non_physical_keys(int virtualKey)
    {
        Assert.Null(KeyClassifier.Classify(virtualKey));
    }

    [Fact]
    public void Every_category_except_typing_has_at_least_one_key()
    {
        var seen = new System.Collections.Generic.HashSet<KeyCategory>();
        for (int vk = 0; vk < 256; vk++)
        {
            if (KeyClassifier.Classify(vk) is KeyCategory category)
            {
                seen.Add(category);
            }
        }

        Assert.Equal(System.Enum.GetValues<KeyCategory>().Length, seen.Count);
    }

    [Fact]
    public void AltGr_fake_control_is_recognised_but_real_left_control_is_not()
    {
        Assert.True(KeyClassifier.IsAltGrFakeControl(0xA2, 0x21D));
        Assert.False(KeyClassifier.IsAltGrFakeControl(0xA2, 0x1D));
    }
}
