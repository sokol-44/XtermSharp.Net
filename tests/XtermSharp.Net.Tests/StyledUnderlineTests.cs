using XtermSharp.Net;
using Xunit;

namespace XtermSharp.Net.Tests;

/// <summary>
/// SGR underline extensions (<c>4:x</c>, <c>21</c>, <c>58/59</c>) as projected on
/// written cells through <see cref="BufferCell"/>.
/// </summary>
public class StyledUnderlineTests
{
    static BufferCell Cell(string sgr)
    {
        var h = new TerminalHarness();
        h.Feed(sgr + "X");
        return h.Cell(0, 0);
    }

    [Fact]
    public void Bare4_SetsSingleUnderline()
    {
        Assert.Equal(UnderlineStyle.Single, Cell("\x1b[4m").UnderlineStyle);
    }

    [Theory]
    [InlineData(1, UnderlineStyle.Single)]
    [InlineData(2, UnderlineStyle.Double)]
    [InlineData(3, UnderlineStyle.Curly)]
    [InlineData(4, UnderlineStyle.Dotted)]
    [InlineData(5, UnderlineStyle.Dashed)]
    public void Sgr4Subparam_SetsStyle(int style, UnderlineStyle expected)
    {
        Assert.Equal(expected, Cell($"\x1b[4:{style}m").UnderlineStyle);
    }

    [Fact]
    public void Sgr4_0_ClearsUnderline()
    {
        Assert.Equal(UnderlineStyle.None, Cell("\x1b[4m\x1b[4:0m").UnderlineStyle);
    }

    [Fact]
    public void Sgr21_SetsDoubleUnderline()
    {
        Assert.Equal(UnderlineStyle.Double, Cell("\x1b[21m").UnderlineStyle);
    }

    [Fact]
    public void Sgr24_ClearsStyle_ButKeepsColor()
    {
        var c = Cell("\x1b[4:3;58;5;68m\x1b[24m");
        Assert.Equal(UnderlineStyle.None, c.UnderlineStyle);
        Assert.Equal(68, c.UnderlineColorIndex);
    }

    [Fact]
    public void Sgr58_5_SetsUnderlineColor()
    {
        Assert.Equal(68, Cell("\x1b[58;5;68m").UnderlineColorIndex);
    }

    [Fact]
    public void Sgr58_2_SetsUnderlineColorFromTruecolor()
    {
        var c = Cell("\x1b[58;2;255;0;0m");
        Assert.NotEqual(CharacterAttribute.DefaultUnderlineColor, c.UnderlineColorIndex);
    }

    [Fact]
    public void Sgr58_ColonForm_SetsUnderlineColor()
    {
        Assert.Equal(68, Cell("\x1b[58:5:68m").UnderlineColorIndex);
    }

    [Fact]
    public void Sgr58_TruecolorColonFormWithColorSpace()
    {
        var c = Cell("\x1b[58:2::255:0:0m");
        Assert.NotEqual(CharacterAttribute.DefaultUnderlineColor, c.UnderlineColorIndex);
    }

    [Fact]
    public void Sgr59_ResetsUnderlineColor()
    {
        var c = Cell("\x1b[58;5;68m\x1b[59m");
        Assert.Equal(CharacterAttribute.DefaultUnderlineColor, c.UnderlineColorIndex);
    }

    [Fact]
    public void Sgr0_ResetsStyleAndColor()
    {
        var c = Cell("\x1b[4:3;58;5;68m\x1b[0m");
        Assert.Equal(UnderlineStyle.None, c.UnderlineStyle);
        Assert.Equal(CharacterAttribute.DefaultUnderlineColor, c.UnderlineColorIndex);
    }

    [Fact]
    public void Sgr38_ColonForm_SetsForeground()
    {
        Assert.Equal(1, Cell("\x1b[38:5:1m").ForegroundColorIndex);
    }

    [Fact]
    public void LegacyAttribute_StillCarriesFlagsAndColors()
    {
        var c = Cell("\x1b[4;31m");
        var flags = (FLAGS)(c.Attribute >> 18);
        Assert.True(flags.HasFlag(FLAGS.UNDERLINE));
        Assert.Equal(1, c.ForegroundColorIndex);
    }

    [Fact]
    public void Decrqss_ReportsUnderlineStyleAndColor()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b[4:3;58;5;68m");
        h.Feed("\x1bP$qm\x1b\\"); // DECRQSS: request SGR

        Assert.Contains("4:3", h.Responses);
        Assert.Contains("58;5;68", h.Responses);
    }

    [Fact]
    public void Truncated58_StopsParsingRemainingParams()
    {
        // "58" without a color spec: the rest of this SGR is ignored (xterm behavior).
        var c = Cell("\x1b[58;1m");
        var flags = (FLAGS)(c.Attribute >> 18);
        Assert.False(flags.HasFlag(FLAGS.BOLD));
    }
}
