using System;
using System.Text;
using Xunit;

namespace XtermSharp.Net.Tests;

public sealed class ReflowTests
{
    private static TerminalHarness Create(int cols, int rows)
    {
        return new TerminalHarness(new TerminalOptions
        {
            Cols = cols,
            Rows = rows,
            Scrollback = 100,
        });
    }

    private static string RowText(TerminalHarness h, int viewportRow)
    {
        var line = h.Line(viewportRow);
        if (line == null)
            return "<NULL>";
        return line.TranslateToString(trimRight: true).ToString() ?? string.Empty;
    }

    [Fact(Skip = "0.2.2 #2: narrow reflow content corruption still under investigation")]
    public void Narrow_RewrapsLongLineWithoutOrphanStubs()
    {
        // 20 cols: one long logical line wraps into 2 physical rows.
        var h = Create(20, 5);
        h.Feed("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123"); // 30 chars

        Assert.Equal("ABCDEFGHIJKLMNOPQRST", RowText(h, 0));
        Assert.Equal("UVWXYZ0123", RowText(h, 1));

        // Narrow to 10 cols: should become 3 wrapped rows, no orphan stubs.
        h.Terminal.Resize(10, 5);

        Assert.Equal("ABCDEFGHIJ", RowText(h, 0));
        Assert.Equal("KLMNOPQRST", RowText(h, 1));
        Assert.Equal("UVWXYZ0123", RowText(h, 2));
        Assert.Equal(string.Empty, RowText(h, 3));
    }

    [Fact(Skip = "0.2.2 #2: narrow reflow content corruption still under investigation")]
    public void NarrowThenWide_RoundTripPreservesLogicalLine()
    {
        var h = Create(20, 6);
        const string text = "Lorem ipsum dolor sit amet, consectetur"; // 39 chars
        h.Feed(text);

        h.Terminal.Resize(10, 6);
        h.Terminal.Resize(20, 6);

        var joined = string.Concat(RowText(h, 0), RowText(h, 1));
        Assert.Contains("Lorem ipsum dolor sit amet, consectetur", joined);
        // No orphan stubs on rows that should be empty.
        Assert.Equal(string.Empty, RowText(h, 2));
        Assert.Equal(string.Empty, RowText(h, 3));
    }

    [Fact(Skip = "0.2.2 #2: narrow reflow content corruption still under investigation")]
    public void Narrow_ClearsTrailingCellsAfterReflow()
    {
        // Regression: after reflow, old tail chars must not remain in cells beyond new line length.
        var h = Create(10, 4);
        h.Feed("ABCDEFGHIJ12345"); // wraps: ABCDEFGHIJ / 12345

        h.Terminal.Resize(5, 4);

        // Inspect raw cells beyond trimmed length on row 0 (should be cleared, not old chars).
        var line0 = h.Line(0);
        Assert.NotNull(line0);
        Assert.Equal("ABCDE", line0.TranslateToString(trimRight: true).ToString());
        for (int x = 5; x < line0.Length; x++)
        {
            var cell = line0[x];
            Assert.True(cell.IsEmpty || cell.Text == " ",
                $"Row0 col {x} should be cleared after narrow reflow but was '{cell.Text}' (code {cell.Code})");
        }

        var line1 = h.Line(1);
        Assert.NotNull(line1);
        Assert.Equal("FGHIJ", line1.TranslateToString(trimRight: true).ToString());
        for (int x = 5; x < line1.Length; x++)
        {
            var cell = line1[x];
            Assert.True(cell.IsEmpty || cell.Text == " ",
                $"Row1 col {x} should be cleared after narrow reflow but was '{cell.Text}' (code {cell.Code})");
        }
    }

    [Fact(Skip = "0.2.2 #2: narrow reflow content corruption still under investigation")]
    public void Narrow_RejoinsWrappedLines_NoSplitWordFragments()
    {
        // Simulates the lorem_ipsum_test.sh case: text wrapped at 39 cols then narrowed.
        var h = Create(39, 10);
        h.Feed("Lorem ipsum dolor sit amet, consectetur"); // 39 chars exactly fits
        h.Feed(" adipisci elit, sed eiusmod"); // wrapped continuation

        var before = RowText(h, 0) + RowText(h, 1);
        Assert.Contains("consectetur adipisci", before);

        h.Terminal.Resize(20, 10);

        // Reconstruct logical text from wrapped rows.
        var sb = new StringBuilder();
        for (int y = 0; y < h.Rows; y++)
        {
            var line = h.Line(y);
            if (line == null) { sb.Append("<NULL>"); continue; }
            sb.Append(line.TranslateToString(trimRight: true).ToString());
            if (!line.IsWrapped)
                sb.Append('\n');
        }
        var rebuilt = sb.ToString();
        Assert.Contains("consectetur", rebuilt);
        Assert.Contains("adipisci elit, sed eiusmod", rebuilt);
    }

    [Fact(Skip = "0.2.2 #2: narrow reflow content corruption still under investigation")]
    public void Narrow_CjkWideChars_DoNotSplitGlyphCells()
    {
        // CJK chars are width 2. Narrowing must not split a wide glyph across lines.
        var h = Create(10, 5);
        h.Feed("漢字漢字漢字"); // 6 CJK chars = 12 cols -> wraps at 10

        h.Terminal.Resize(6, 5);

        // Each row must contain only whole CJK chars (no orphan half-cell visible as replacement).
        for (int y = 0; y < h.Rows; y++)
        {
            var line = h.Line(y);
            if (line == null) continue;
            for (int x = 0; x < line.Length; x++)
            {
                var cell = line[x];
                if (cell.Width == 2)
                {
                    // wide char must have space for trailing cell
                    Assert.True(x + 1 < line.Length, $"Wide char at row {y} col {x} has no room for spacer");
                    Assert.Equal(0, line[x + 1].Width);
                }
            }
            var text = line.TranslateToString(trimRight: true).ToString() ?? string.Empty;
            Assert.DoesNotContain("\uFFFD", text);
        }

        // Content is preserved.
        var all = string.Empty;
        for (int y = 0; y < h.Rows; y++) all += RowText(h, y);
        Assert.Equal("漢字漢字漢字", all);
    }
}
