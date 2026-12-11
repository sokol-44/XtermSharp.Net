using Xunit;

namespace XtermSharp.Net.Tests;

public sealed class EraseEditingTests
{
    [Fact]
    public void Backspace_MovesCursorLeft_DoesNotErase()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 20, Rows = 5 });
        h.Feed("abcdef");
        h.Feed("\b\b\b");
        h.Feed("XYZ");
        Assert.Equal("abcXYZ", h.Screen()[0]);
    }

    [Fact]
    public void CsiK_EraseToEnd_ClearsTail()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 20, Rows = 5 });
        h.Feed("hello world");
        h.Feed("\r"); // CR
        h.Feed("hi");
        h.Feed("\u001b[K"); // EL 0
        Assert.Equal("hi", h.Screen()[0]);
    }

    [Fact]
    public void ChaThenEl_HistoryRecallReplacement_ClearsOldTail()
    {
        // Common PSReadLine/readline redraw: move to col 1, write new text, erase to end.
        var h = new TerminalHarness(new TerminalOptions { Cols = 30, Rows = 5 });
        h.Feed("prompt$ old-long-command");
        h.Feed("\u001b[1G"); // CHA 1
        h.Feed("prompt$ new");
        h.Feed("\u001b[K"); // EL 0
        Assert.Equal("prompt$ new", h.Screen()[0]);
    }

    [Fact]
    public void Csi1K_EraseToStart_ErasesThroughCursor()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 20, Rows = 5 });
        h.Feed("abcdef");
        h.Feed("\b\b\b"); // cursor at col 3 (on 'd')
        h.Feed("\u001b[1K"); // EL 1 erase from start through cursor (inclusive)
        Assert.Equal("    ef", h.Screen()[0]);
    }

    [Fact]
    public void Ech_EraseChars_ClearsAtCursorWithoutMovingCursor()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 20, Rows = 5 });
        h.Feed("abcdef");
        h.Feed("\b\b\b"); // cursor at col 3
        h.Feed("\u001b[2X"); // ECH 2
        Assert.Equal("abc  f", h.Screen()[0]);
        Assert.Equal(3, h.CursorX);
    }
}
