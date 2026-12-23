using System.Collections.Generic;
using XtermSharp.Net;
using Xunit;

namespace XtermSharp.Net.Tests;

/// <summary>
/// OSC 133 shell-integration markers: per-line flags, exit codes, host event,
/// alt-screen guard and reflow survival.
/// </summary>
public class Osc133ShellIntegrationTests
{
    [Fact]
    public void EachMarker_IsRecordedOnTheCursorLine()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b]133;A\x07");
        Assert.Equal(ShellIntegrationMarker.PromptStart, h.Cell(0, 0).Markers);

        h.Feed("\x1b]133;B\x07");
        Assert.Equal(
            ShellIntegrationMarker.PromptStart | ShellIntegrationMarker.CommandStart,
            h.Cell(0, 0).Markers);

        h.Feed("\x1b]133;C\x07");
        h.Feed("\x1b]133;D\x07");
        Assert.Equal(
            ShellIntegrationMarker.PromptStart | ShellIntegrationMarker.CommandStart
            | ShellIntegrationMarker.OutputStart | ShellIntegrationMarker.CommandEnd,
            h.Cell(0, 0).Markers);
    }

    [Fact]
    public void StTerminated_IsParsed()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b]133;A\x1b\\");
        Assert.Equal(ShellIntegrationMarker.PromptStart, h.Cell(0, 0).Markers);
    }

    [Theory]
    [InlineData("\x1b]133;D;7\x07", 7)]
    [InlineData("\x1b]133;D;0\x07", 0)]
    [InlineData("\x1b]133;D\x07", -1)]
    [InlineData("\x1b]133;D;nope\x07", -1)]
    [InlineData("\x1b]133;D;5;extra\x07", 5)]
    public void CommandEnd_RecordsExitCode(string sequence, int expected)
    {
        var h = new TerminalHarness();
        h.Feed(sequence);

        var cell = h.Cell(0, 0);
        Assert.True(cell.Markers.HasFlag(ShellIntegrationMarker.CommandEnd));
        Assert.Equal(expected, cell.CommandExitCode);
    }

    [Theory]
    [InlineData("\x1b]133\x07")]
    [InlineData("\x1b]133;\x07")]
    [InlineData("\x1b]133;X\x07")]
    [InlineData("\x1b]133;P;k=s\x07")]
    public void MalformedOrIgnored_LeaveNoMarker(string sequence)
    {
        var h = new TerminalHarness();
        h.Feed(sequence);
        Assert.Equal(ShellIntegrationMarker.None, h.Cell(0, 0).Markers);
    }

    [Fact]
    public void OversizedPayload_IsIgnored()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b]133;A;" + new string('a', 5000) + "\x07");
        Assert.Equal(ShellIntegrationMarker.None, h.Cell(0, 0).Markers);
    }

    [Fact]
    public void AltScreen_IsIgnored()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[?1049h");
        h.Feed("\x1b]133;A\x07");
        Assert.Equal(ShellIntegrationMarker.None, h.Cell(0, 0).Markers);

        h.Feed("\x1b[?1049l");
        Assert.Equal(ShellIntegrationMarker.None, h.Cell(0, 0).Markers);
    }

    [Fact]
    public void Event_ReportsMarkerAndExitCode()
    {
        var h = new TerminalHarness();
        var seen = new List<(ShellIntegrationMarker Marker, int ExitCode)>();
        h.Terminal.ShellIntegrationMarked += (_, marker, code) => seen.Add((marker, code));

        h.Feed("\x1b]133;A\x07");
        h.Feed("\x1b]133;D;3\x07");

        Assert.Equal(
            new[] { (ShellIntegrationMarker.PromptStart, -1), (ShellIntegrationMarker.CommandEnd, 3) },
            seen);
    }

    [Fact]
    public void Marker_SurvivesScrollIntoScrollback()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 20, Rows = 5 });
        h.Feed("\x1b]133;A\x07");
        for (var i = 0; i < 5; i++)
        {
            h.Feed($"line{i}\r\n");
        }

        var buffer = h.Terminal.Buffer;
        var found = false;
        for (var i = 0; i < buffer.ScrollbackCount + h.Rows; i++)
        {
            if (buffer.GetLine(i)[0].Markers.HasFlag(ShellIntegrationMarker.PromptStart))
            {
                found = true;
                break;
            }
        }
        Assert.True(found);
    }

    [Fact]
    public void Marker_SurvivesNarrowerReflow()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 80, Rows = 10 });
        h.Feed("\x1b]133;A\x07");
        h.Feed("hello world " + new string('x', 60) + "\r\n");

        h.Terminal.Resize(40, 10);

        var buffer = h.Terminal.Buffer;
        var found = false;
        for (var i = 0; i < buffer.ScrollbackCount + h.Rows; i++)
        {
            var line = buffer.GetLine(i);
            if (line.TranslateToString(true).StartsWith("hello world", System.StringComparison.Ordinal))
            {
                found = true;
                Assert.True(line[0].Markers.HasFlag(ShellIntegrationMarker.PromptStart));
                break;
            }
        }
        Assert.True(found);
    }

    [Fact]
    public void Marker_MergedWhenLinesJoinOnWiderReflow()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 20, Rows = 10 });
        h.Feed(new string('a', 25)); // wraps: 20 + 5
        h.Feed("\x1b]133;A\x07");    // marker on the wrapped fragment line

        h.Terminal.Resize(80, 10);

        var line = h.Terminal.Buffer.GetLine(0);
        Assert.Equal(25, line.TranslateToString(true).Length);
        Assert.True(line[0].Markers.HasFlag(ShellIntegrationMarker.PromptStart));
    }
}
