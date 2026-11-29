using Clickable.Core.Keyboard;

namespace Clickable.Core.Tests.Keyboard;

public class RepeatFilterTests
{
    [Fact]
    public void Second_down_without_up_is_a_repeat()
    {
        var filter = new RepeatFilter();
        Assert.Equal(KeyTransition.FirstPress, filter.Observe(0x41, true, 0));
        Assert.Equal(KeyTransition.Repeat, filter.Observe(0x41, true, 500));
        Assert.Equal(KeyTransition.Repeat, filter.Observe(0x41, true, 533));
        Assert.Equal(KeyTransition.Release, filter.Observe(0x41, false, 540));
        Assert.Equal(KeyTransition.FirstPress, filter.Observe(0x41, true, 600));
    }

    [Fact]
    public void Missed_key_up_does_not_leave_key_stuck()
    {
        var filter = new RepeatFilter();
        filter.Observe(0xA2, true, 0); // Ctrl down, then the key-up is lost (e.g. Ctrl+Alt+Del screen).
        Assert.Equal(KeyTransition.FirstPress, filter.Observe(0xA2, true, RepeatFilter.StaleAfterMs + 1));
    }

    [Fact]
    public void Reset_forgets_held_keys()
    {
        var filter = new RepeatFilter();
        filter.Observe(0x41, true, 0);
        filter.Observe(0x42, true, 0);
        Assert.Equal(2, filter.HeldKeyCount);
        filter.Reset();
        Assert.Equal(0, filter.HeldKeyCount);
        Assert.Equal(KeyTransition.FirstPress, filter.Observe(0x41, true, 10));
    }

    [Fact]
    public void Keys_are_tracked_independently()
    {
        var filter = new RepeatFilter();
        Assert.Equal(KeyTransition.FirstPress, filter.Observe(0xA0, true, 0)); // Shift held
        Assert.Equal(KeyTransition.FirstPress, filter.Observe(0x41, true, 10)); // A
        Assert.Equal(KeyTransition.Release, filter.Observe(0x41, false, 20));
        Assert.Equal(KeyTransition.Repeat, filter.Observe(0xA0, true, 40));
    }
}
