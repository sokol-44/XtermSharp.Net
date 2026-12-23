using Xunit;

namespace XtermSharp.Net.Tests;

/// <summary>
/// CSI subparameter carriage (':' separated values) added for SGR 4:x / 58:
/// base parameters must be unaffected and the sequence must reach its handler
/// unflattened (no ":" -> ";" reinterpretation).
/// </summary>
public class CsiSubParamTests
{
    [Fact]
    public void SubParam_ReachesSgr_WithoutFlattening()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[2:5mX");

        var flags = (FLAGS)(h.Cell(0, 0).Attribute >> 18);
        Assert.True(flags.HasFlag(FLAGS.DIM));
        Assert.False(flags.HasFlag(FLAGS.BLINK)); // a flattened 2;5 would blink
    }

    [Fact]
    public void SubParam_DoesNotAffectBaseParams_ForOtherCsi()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[1;2:3H");
        h.Feed("X");

        Assert.Equal(" X", h.Line(0).TranslateToString(trimRight: true).ToString());
        Assert.Equal((2, 0), h.Cursor);
    }

    [Fact]
    public void SubParam_UnderlineStillSetsFlag()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[4:3mX");

        var flags = (FLAGS)(h.Cell(0, 0).Attribute >> 18);
        Assert.True(flags.HasFlag(FLAGS.UNDERLINE));
    }
}
