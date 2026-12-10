using System;
using System.Linq;
using System.Text;
using XtermSharp.Net;
using XtermSharp.Net.Avalonia.Bridge;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Selection service behaviour the control relies on (drag ordering, bounds
/// clamping, stale anchors after a scrollback trim). Engine-level, no window.
/// </summary>
public sealed class SelectionTests
{
    /// <summary>Feeds text synchronously under the terminal lock.</summary>
    /// <param name="bridge">Bridge under test.</param>
    /// <param name="text">VT/UTF-8 text.</param>
    private static void Feed(TerminalBridge bridge, string text)
    {
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(Encoding.UTF8.GetBytes(text));
        }
    }

    /// <summary>Clearing scrollback with an active selection must not throw on later reads.</summary>
    [Fact]
    public void ClearScrollback_WithActiveSelection_NoCrash()
    {
        using var bridge = new TerminalBridge();
        // Push 200 lines into history.
        Feed(bridge, string.Concat(Enumerable.Range(0, 200).Select(i => $"line {i}\r\n")));
        var selection = new SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.StartSelection(0, 0);
            selection.DragExtend(150, 10);
        }

        bridge.ClearScrollback();

        // Selection reads after the trim must not throw (stale anchors tolerated).
        lock (bridge.AcquireLock())
        {
            var ex = Record.Exception(() => selection.GetSelectedText());
            Assert.Null(ex);
        }
    }

    /// <summary>An inverted drag (end before start) still yields ordered text.</summary>
    [Fact]
    public void Selection_InvertedDrag_Ordered()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abcdef\r\nghijkl\r\n");
        var selection = new SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.StartSelection(1, 4);
            selection.DragExtend(0, 1); // drag up-left
            var text = selection.GetSelectedText();
            Assert.Contains("bcdef", text); // ordered extraction, not reversed garbage
        }
    }

    /// <summary>Selections beyond the grid bounds clamp without throwing.</summary>
    [Fact]
    public void Selection_BeyondBounds_NoThrow()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "abc\r\n");
        var selection = new SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.StartSelection(-5, -5);
            selection.DragExtend(9999, 9999);
            var ex = Record.Exception(() => selection.GetSelectedText());
            Assert.Null(ex);
        }
    }

    /// <summary>Word selection returns the token under the cursor, not the whole row.</summary>
    [Fact]
    public void SelectWordOrExpression_ReturnsToken()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "echo hello world\r\n");
        var selection = new SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.SelectWordOrExpression(7, 0); // inside "hello"
            var text = selection.GetSelectedText();
            Assert.Equal("hello", text.Trim());
        }
    }

    /// <summary>Row selection covers the row (trailing blanks trimmed on read).</summary>
    [Fact]
    public void SelectRow_SelectsWholeRow()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "first row content\r\nsecond\r\n");
        var selection = new SelectionService(bridge.Terminal);
        lock (bridge.AcquireLock())
        {
            selection.SelectRow(0);
            var text = selection.GetSelectedText();
            Assert.Contains("first row content", text);
            Assert.DoesNotContain("second", text);
        }
    }
}
