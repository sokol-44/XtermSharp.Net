using System;
using System.Text;
using System.Text.Json;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Tests for terminal grid export JSON output used by glyph/visual comparisons.
/// </summary>
public sealed class GridExportTests
{
    [Fact]
    public void ExportViewport_KnownAscii_ProducesComparerCompatibleShape()
    {
        var terminal = new Terminal(options: new TerminalOptions { Cols = 10, Rows = 3, Scrollback = 0 });
        var bytes = Encoding.UTF8.GetBytes("ABC\r\n123");
        terminal.Feed(bytes, bytes.Length);

        var snapshot = GridExport.ExportViewport(terminal, "tiny.txt");
        var json = GridExport.ToJson(snapshot);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        Assert.Equal("XtermSharp.Net", root.GetProperty("source").GetString());
        Assert.Equal(10, root.GetProperty("cols").GetInt32());
        Assert.Equal(3, root.GetProperty("rows").GetInt32());

        var lines = root.GetProperty("lines");
        Assert.Equal(3, lines.GetArrayLength());

        var row0 = lines[0];
        Assert.Equal(0, row0.GetProperty("row").GetInt32());
        Assert.False(row0.GetProperty("isWrapped").GetBoolean());
        var cells0 = row0.GetProperty("cells");
        Assert.Equal(10, cells0.GetArrayLength());

        Assert.Equal("A", cells0[0].GetProperty("chars").GetString());
        Assert.Equal(1, cells0[0].GetProperty("width").GetInt32());
        Assert.Equal("B", cells0[1].GetProperty("chars").GetString());
        Assert.Equal("C", cells0[2].GetProperty("chars").GetString());
        Assert.Equal("", cells0[3].GetProperty("chars").GetString());

        var row1 = lines[1];
        var cells1 = row1.GetProperty("cells");
        Assert.Equal("1", cells1[0].GetProperty("chars").GetString());
        Assert.Equal("2", cells1[1].GetProperty("chars").GetString());
        Assert.Equal("3", cells1[2].GetProperty("chars").GetString());

        // Cursor should be after "3" on row 1 (col 3, row 1)
        Assert.Equal(3, root.GetProperty("cursorX").GetInt32());
        Assert.Equal(1, root.GetProperty("cursorY").GetInt32());
    }
}
