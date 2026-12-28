using Xunit;

namespace XtermSharp.Net.Tests;

/// <summary>
/// Tests for tab-stop behavior when pending wrap is active.
/// </summary>
public class TabStopPendingWrapTests
{
    [Fact]
    public void HT_AtPendingWrap_PreservesWrapForNextPrintable()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 80, Rows = 24 });
        h.Feed(new string('a', 80)); // fills last column -> pending wrap
        h.Feed("\t@");
        Assert.Equal(new string('a', 80), h.Line(0).TranslateToString(trimRight: true).ToString());
        Assert.Equal("@", h.Line(1).TranslateToString(trimRight: true).ToString());
    }

    [Fact]
    public void CHT_AtPendingWrap_PreservesWrapForNextPrintable()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 80, Rows = 24 });
        h.Feed(new string('a', 80));
        h.Feed("\x1b[I@"); // CHT 1
        Assert.Equal(new string('a', 80), h.Line(0).TranslateToString(trimRight: true).ToString());
        Assert.Equal("@", h.Line(1).TranslateToString(trimRight: true).ToString());
    }

    [Fact]
    public void HT_BeforeEol_MovesToNextTabStop()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 80, Rows = 24 });
        h.Feed("1\t2");
        Assert.Equal("1       2", h.Line(0).TranslateToString(trimRight: true).ToString());
    }

    [Fact]
    public void HTS_SetsTabStop_AndHTUsesIt()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 80, Rows = 24 });
        h.Feed("\x1b[1;6H"); // CUP row 1 col 6 (1-based)
        h.Feed("\x1bH");     // HTS at col 5 (0-based)
        h.Feed("\x1b[1;1H"); // home
        h.Feed("\tX");
        Assert.Equal("     X", h.Line(0).TranslateToString(trimRight: true).ToString());
    }

    [Fact]
    public void CBT_AtPendingWrap_PreservesWrapForNextPrintable()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 80, Rows = 24 });
        // 9 tabs then abcdefgh fills cols 72-79 (pending wrap); CBT then '!' must wrap.
        h.Feed("\t\t\t\t\t\t\t\t\tabcdefgh");
        h.Feed("\x1b[Z");
        h.Feed("!");
        var row0 = h.Line(0).TranslateToString(trimRight: true).ToString();
        var row1 = h.Line(1).TranslateToString(trimRight: true).ToString();
        Assert.EndsWith("abcdefgh", row0);
        Assert.Equal("!", row1);
    }
}
