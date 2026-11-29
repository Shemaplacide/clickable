using System.Collections.Generic;
using System.Linq;
using Clickable.Core.Keyboard;

namespace Clickable.Core.Tests.Keyboard;

public class KeySoundRouterTests
{
    private static RoutingOptions Options(
        bool enabled = true,
        PlayOnMode playOn = PlayOnMode.KeyDown,
        RepeatMode repeat = RepeatMode.Throttled,
        bool injected = false,
        Dictionary<KeyCategory, CategoryLevel>? levels = null) =>
        new(enabled, playOn, repeat, injected, levels ?? new Dictionary<KeyCategory, CategoryLevel>());

    private static KeyboardEvent Down(int vk, long t, bool capsOn = false, bool injected = false, int scan = 0) =>
        new(vk, scan, IsKeyDown: true, injected, capsOn, t);

    private static KeyboardEvent Up(int vk, long t, bool capsOn = false) =>
        new(vk, 0, IsKeyDown: false, false, capsOn, t);

    [Fact]
    public void Letter_key_down_plays_typing_sound_once()
    {
        var router = new KeySoundRouter(Options());
        Assert.True(router.TryRoute(Down(0x41, 0), out SoundRequest request));
        Assert.Equal(SoundSlot.Typing, request.Slot);
        Assert.Equal(1f, request.Gain);
        Assert.False(router.TryRoute(Up(0x41, 50), out _));
    }

    [Fact]
    public void Held_shift_plays_only_once()
    {
        var router = new KeySoundRouter(Options(repeat: RepeatMode.Every));
        Assert.True(router.TryRoute(Down(0xA0, 0), out _));
        for (int t = 500; t < 2000; t += 33)
        {
            Assert.False(router.TryRoute(Down(0xA0, t), out _));
        }
    }

    [Fact]
    public void Throttled_repeats_are_quieter_and_rate_limited()
    {
        var router = new KeySoundRouter(Options(repeat: RepeatMode.Throttled));
        Assert.True(router.TryRoute(Down(0x08, 0), out _));

        var played = new List<SoundRequest>();
        for (int t = 500; t <= 1000; t += 33)
        {
            if (router.TryRoute(Down(0x08, t), out SoundRequest r))
            {
                played.Add(r);
            }
        }

        Assert.InRange(played.Count, 4, 6); // ~500 ms of repeats at one sound per 100 ms
        Assert.All(played, r => Assert.True(r.Gain < 1f));
    }

    [Fact]
    public void Repeat_off_plays_only_first_press()
    {
        var router = new KeySoundRouter(Options(repeat: RepeatMode.Off));
        Assert.True(router.TryRoute(Down(0x25, 0), out _));
        Assert.False(router.TryRoute(Down(0x25, 500), out _));
        Assert.False(router.TryRoute(Down(0x25, 533), out _));
    }

    [Fact]
    public void Every_repeat_plays_each_auto_repeat()
    {
        var router = new KeySoundRouter(Options(repeat: RepeatMode.Every));
        router.TryRoute(Down(0x20, 0), out _);
        int count = Enumerable.Range(1, 10).Count(i => router.TryRoute(Down(0x20, 500 + i * 33), out _));
        Assert.Equal(10, count);
    }

    [Theory]
    [InlineData(false, SoundSlot.CapsLockOn)]
    [InlineData(true, SoundSlot.CapsLockOff)]
    public void Caps_lock_key_down_plays_cue_for_the_new_state(bool wasOn, SoundSlot expected)
    {
        var router = new KeySoundRouter(Options());
        Assert.True(router.TryRoute(Down(0x14, 0, capsOn: wasOn), out SoundRequest request));
        Assert.Equal(expected, request.Slot);
    }

    [Fact]
    public void Caps_lock_key_up_mode_reads_state_after_toggle()
    {
        var router = new KeySoundRouter(Options(playOn: PlayOnMode.KeyUp));
        Assert.False(router.TryRoute(Down(0x14, 0, capsOn: false), out _));
        Assert.True(router.TryRoute(Up(0x14, 80, capsOn: true), out SoundRequest request));
        Assert.Equal(SoundSlot.CapsLockOn, request.Slot);
    }

    [Fact]
    public void Key_up_mode_plays_on_release_only()
    {
        var router = new KeySoundRouter(Options(playOn: PlayOnMode.KeyUp));
        Assert.False(router.TryRoute(Down(0x0D, 0), out _));
        Assert.False(router.TryRoute(Down(0x0D, 500), out _));
        Assert.True(router.TryRoute(Up(0x0D, 600), out SoundRequest request));
        Assert.Equal(SoundSlot.Enter, request.Slot);
    }

    [Fact]
    public void Disabled_router_is_silent_but_keeps_tracking_held_keys()
    {
        var router = new KeySoundRouter(Options(enabled: false));
        Assert.False(router.TryRoute(Down(0x41, 0), out _));

        // Re-enable while A is still held: the next auto-repeat must not sound like a fresh press.
        router.Options = Options(enabled: true, repeat: RepeatMode.Off);
        Assert.False(router.TryRoute(Down(0x41, 500), out _));
    }

    [Fact]
    public void Muted_category_is_silent_and_volume_scales_gain()
    {
        var levels = new Dictionary<KeyCategory, CategoryLevel>
        {
            [KeyCategory.Ctrl] = new(0.5, Muted: true),
            [KeyCategory.Enter] = new(0.25, Muted: false),
        };
        var router = new KeySoundRouter(Options(levels: levels));
        Assert.False(router.TryRoute(Down(0xA2, 0), out _));
        Assert.True(router.TryRoute(Down(0x0D, 10), out SoundRequest enter));
        Assert.Equal(0.25f, enter.Gain, 3);
    }

    [Fact]
    public void Injected_keys_are_ignored_unless_enabled()
    {
        var router = new KeySoundRouter(Options(injected: false));
        Assert.False(router.TryRoute(Down(0x41, 0, injected: true), out _));

        router.Options = Options(injected: true);
        Assert.True(router.TryRoute(Down(0x42, 10, injected: true), out _));
    }

    [Fact]
    public void AltGr_plays_alt_but_not_its_fake_control()
    {
        var router = new KeySoundRouter(Options());
        Assert.False(router.TryRoute(Down(0xA2, 0, scan: 0x21D), out _));
        Assert.True(router.TryRoute(Down(0xA5, 1), out SoundRequest alt));
        Assert.Equal(SoundSlot.Alt, alt.Slot);
    }

    [Fact]
    public void Ctrl_c_combination_plays_ctrl_then_typing()
    {
        var router = new KeySoundRouter(Options());
        Assert.True(router.TryRoute(Down(0xA2, 0), out SoundRequest ctrl));
        Assert.True(router.TryRoute(Down(0x43, 40), out SoundRequest c));
        Assert.Equal(SoundSlot.Ctrl, ctrl.Slot);
        Assert.Equal(SoundSlot.Typing, c.Slot);
    }

    [Fact]
    public void Reset_key_state_clears_stuck_modifiers()
    {
        var router = new KeySoundRouter(Options());
        Assert.True(router.TryRoute(Down(0xA2, 0), out _));
        router.ResetKeyState(); // e.g. session unlocked after Ctrl+Alt+Del swallowed the key-up
        Assert.True(router.TryRoute(Down(0xA2, 100), out _));
    }

    [Fact]
    public void Media_keys_are_silent()
    {
        var router = new KeySoundRouter(Options());
        Assert.False(router.TryRoute(Down(0xAF, 0), out _)); // Volume up
    }

    [Fact]
    public void Slot_and_category_mappings_round_trip()
    {
        foreach (KeyCategory category in System.Enum.GetValues<KeyCategory>())
        {
            SoundSlot slot = SoundSlots.PreviewSlotOf(category);
            KeyCategory back = SoundSlots.CategoryOf(slot);
            Assert.Equal(category == KeyCategory.OtherKeys ? KeyCategory.Typing : category, back);
        }
    }
}
