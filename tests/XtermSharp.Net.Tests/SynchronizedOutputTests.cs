using Xunit;

namespace XtermSharp.Net.Tests;

/// <summary>
/// DEC 2026 (synchronized output): while the mode is set, dirty rows are deferred and
/// published as one update range when the mode is reset.
/// </summary>
public class SynchronizedOutputTests
{
    static (int Start, int End) Range(TerminalHarness h)
    {
        h.Terminal.GetUpdateRange(out var start, out var end);
        return (start, end);
    }

    static void AssertEmpty(TerminalHarness h)
    {
        var (start, end) = Range(h);
        Assert.True(end < 0 || start > end, $"expected empty range, got ({start},{end})");
    }

    [Fact]
    public void Set_DefersUpdateRange_UntilReset()
    {
        var h = new TerminalHarness();
        h.Terminal.ClearUpdateRange();

        h.Feed("\x1b[?2026h");
        Assert.True(h.Terminal.SynchronizedOutput);
        h.Feed("abc");

        AssertEmpty(h);
        Assert.Equal("abc", h.Screen()[0]);

        h.Feed("\x1b[?2026l");
        Assert.False(h.Terminal.SynchronizedOutput);
        Assert.Equal((0, 0), Range(h));
    }

    [Fact]
    public void ContentIsWritten_WhileSynchronized()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[?2026h");
        h.Feed("hello\r\nworld");

        Assert.Equal("hello", h.Screen()[0]);
        Assert.Equal("world", h.Screen()[1]);
    }

    [Fact]
    public void Reset_MergesPendingWithExistingRange()
    {
        var h = new TerminalHarness();
        h.Terminal.ClearUpdateRange();

        h.Feed("a"); // row 0
        h.Feed("\x1b[?2026h");
        h.Feed("\x1b[6;1Hb"); // row 5
        h.Feed("\x1b[?2026l");

        Assert.Equal((0, 5), Range(h));
    }

    [Fact]
    public void RepeatedSet_SingleResetEndsSynchronization()
    {
        var h = new TerminalHarness();
        h.Terminal.ClearUpdateRange();

        h.Feed("\x1b[?2026h\x1b[?2026h");
        h.Feed("x");
        h.Feed("\x1b[?2026l");

        Assert.False(h.Terminal.SynchronizedOutput);
        Assert.Equal((0, 0), Range(h));
    }

    [Fact]
    public void ResetWhenNotSet_DoesNotDirtyRange()
    {
        var h = new TerminalHarness();
        h.Terminal.ClearUpdateRange();

        h.Feed("\x1b[?2026l");

        AssertEmpty(h);
    }

    [Fact]
    public void ClearUpdateRange_KeepsPendingRows()
    {
        var h = new TerminalHarness();
        h.Terminal.ClearUpdateRange();

        h.Feed("\x1b[?2026h");
        h.Feed("z");
        h.Terminal.ClearUpdateRange(); // host clears while synchronized
        h.Feed("\x1b[?2026l");

        Assert.Equal((0, 0), Range(h));
    }

    [Fact]
    public void Ris_ClearsSynchronizedOutput()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[?2026h");

        h.Feed("\u001bc"); // RIS

        Assert.False(h.Terminal.SynchronizedOutput);
    }

    [Fact]
    public void Decstr_ClearsSynchronizedOutput()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[?2026h");

        h.Feed("\x1b[!p"); // DECSTR

        Assert.False(h.Terminal.SynchronizedOutput);
    }

    [Fact]
    public void WithoutMode_UpdateRangeBehavesAsBefore()
    {
        var h = new TerminalHarness();
        h.Terminal.ClearUpdateRange();

        h.Feed("q");

        Assert.Equal((0, 0), Range(h));
    }
}
