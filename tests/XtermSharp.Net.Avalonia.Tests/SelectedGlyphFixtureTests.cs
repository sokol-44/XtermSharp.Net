using System.Text;
using System.Text.Json;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Selected 1215 fixture assertions (F09-F12/F17/F18) - deterministic structural/grid checks.
/// </summary>
public sealed class SelectedGlyphFixtureTests
{
    private static Terminal CreateTerminal(int cols = 20, int rows = 4)
        => new Terminal(options: new TerminalOptions { Cols = cols, Rows = rows, Scrollback = 0 });

    private static void Feed(Terminal terminal, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        terminal.Feed(bytes, bytes.Length);
    }

    private static BufferLine Line(Terminal terminal, int row = 0)
        => ((Buffer)terminal.Buffer).Lines[((Buffer)terminal.Buffer).YDisp + row];

    [Fact]
    public void F09_CjkWideChar_OccupiesTwoCells_AndAdvancesCursorByTwo()
    {
        var t = CreateTerminal();
        Feed(t, "\u3042B"); // あ + B

        var line = Line(t);
        var c0 = line[0];
        var c1 = line[1];
        var c2 = line[2];

        Assert.Equal(0x3042, c0.Code);
        Assert.Equal(2, c0.Width);
        Assert.Equal(0, c1.Code);   // spacer
        Assert.Equal(0, c1.Width);
        Assert.Equal('B', c2.Code);
        Assert.Equal(1, c2.Width);
        Assert.Equal(3, ((Buffer)t.Buffer).X);

        // Grid export shape is compatible (chars/width present).
        var json = GridExport.ToJson(GridExport.ExportViewport(t, "f09-cjk.txt"));
        using var doc = JsonDocument.Parse(json);
        var cells = doc.RootElement.GetProperty("lines")[0].GetProperty("cells");
        Assert.Equal("\u3042", cells[0].GetProperty("chars").GetString());
        Assert.Equal(2, cells[0].GetProperty("width").GetInt32());
        Assert.Equal("", cells[1].GetProperty("chars").GetString());
        Assert.Equal(0, cells[1].GetProperty("width").GetInt32());
        Assert.Equal("B", cells[2].GetProperty("chars").GetString());
    }

    [Fact]
    public void F10_ThaiCombining_DoesNotCorruptBaseChar_AndDoesNotAdvanceCursor()
    {
        var t = CreateTerminal();
        Feed(t, "\u0E01\u0E34"); // ก + ◌ิ (sara i, combining)

        var line = Line(t);
        var c0 = line[0];
        var c1 = line[1];

        // Base char must remain intact (no codepoint addition corruption).
        Assert.Equal(0x0E01, c0.Code);
        Assert.Equal(1, c0.Width);
        // Combining mark should not occupy next cell as a normal printable char.
        Assert.Equal(0, c1.Code);
        // Cursor should advance only for the base char (combining mark width 0).
        Assert.Equal(1, ((Buffer)t.Buffer).X);
    }

    [Fact]
    public void F11_Mongolian_PreservesCodepointAndWidth()
    {
        var t = CreateTerminal();
        Feed(t, "\u1820"); // Mongolian letter A

        var c0 = Line(t)[0];
        Assert.Equal(0x1820, c0.Code);
        Assert.Equal(1, c0.Width);
        Assert.Equal(1, ((Buffer)t.Buffer).X);
    }

    [Fact]
    public void F12_Cherokee_PreservesCodepointAndWidth()
    {
        var t = CreateTerminal();
        Feed(t, "\u13A0"); // Cherokee letter A

        var c0 = Line(t)[0];
        Assert.Equal(0x13A0, c0.Code);
        Assert.Equal(1, c0.Width);
        Assert.Equal(1, ((Buffer)t.Buffer).X);
    }

    [Fact]
    public void F17_CombiningMark_DoesNotCorruptBaseOrLeakIntoNextCell()
    {
        var t = CreateTerminal();
        Feed(t, "e\u0301x"); // e + combining acute + x

        var line = Line(t);
        var c0 = line[0];
        var c1 = line[1];
        var c2 = line[2];

        // Base char must remain 'e' (not corrupted by adding combining scalar).
        Assert.Equal('e', c0.Code);
        Assert.Equal(1, c0.Width);
        // Next printable char must land in next cell (no overlap/leak).
        Assert.Equal('x', c1.Code);
        Assert.Equal(1, c1.Width);
        Assert.Equal(0, c2.Code);
        Assert.Equal(2, ((Buffer)t.Buffer).X);
    }

    [Fact]
    public void F18_FallbackPolicy_CodepointPreservedInBuffer_NoCorruption()
    {
        // Use a deterministic codepoint outside common BMP font coverage; buffer must
        // preserve the codepoint/width deterministically (rendering fallback is separate).
        var t = CreateTerminal();
        Feed(t, "\uFFFD"); // replacement char (explicit missing-glyph marker)

        var c0 = Line(t)[0];
        Assert.Equal(0xFFFD, c0.Code);
        Assert.Equal(1, c0.Width);
        Assert.Equal(1, ((Buffer)t.Buffer).X);

        // Also verify a supplementary-plane codepoint is preserved in buffer model.
        var t2 = CreateTerminal();
        Feed(t2, "\U0001F600"); // 😀 emoji (supplementary plane)
        var e0 = Line(t2)[0];
        Assert.Equal(0x1F600, e0.Code);
        // Width is determined by wcwidth table; assert deterministic non-negative/non-corrupt.
        Assert.True(e0.Width >= 0 && e0.Width <= 2);
        Assert.True(((Buffer)t2.Buffer).X >= 1);
    }
}
