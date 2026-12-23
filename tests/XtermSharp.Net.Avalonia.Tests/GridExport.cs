using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using XtermSharp.Net;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Exports Terminal buffer grid to JSON compatible with top-repo
/// tools/glyph-harness/export-xterm-grid.mjs / compare-grids.mjs (work item 1215).
/// </summary>
internal static class GridExport
{
    // XtermSharp FLAGS (CharacterAttribute.cs): BOLD=1, UNDERLINE=2, BLINK=4, INVERSE=8, INVISIBLE=16, DIM=32, ITALIC=64, CrossedOut=128
    // Top-repo exporter flags: Bold=1, Italic=2, Underline=4, Inverse=8, Dim=16, Strikethrough=32, Blink=64, Invisible=128
    private static int MapFlags(int attribute)
    {
        var src = (int)(attribute >> 18);
        var flags = 0;
        if ((src & 1) != 0) flags |= 1;   // BOLD
        if ((src & 64) != 0) flags |= 2;  // ITALIC
        if ((src & 2) != 0) flags |= 4;   // UNDERLINE
        if ((src & 8) != 0) flags |= 8;   // INVERSE
        if ((src & 32) != 0) flags |= 16; // DIM
        if ((src & 128) != 0) flags |= 32; // CrossedOut -> Strikethrough
        if ((src & 4) != 0) flags |= 64;  // BLINK
        if ((src & 16) != 0) flags |= 128; // INVISIBLE
        return flags;
    }

    private static (int mode, int value) MapColor(int index)
    {
        // 256 = Renderer.DefaultColor in XtermSharp.
        if (index == 256 || index < 0) return (0, 0);
        return (1, index);
    }

    public static object ExportViewport(Terminal terminal, string? inputName = null)
    {
        ArgumentNullException.ThrowIfNull(terminal);
        var buffer = (Buffer)terminal.Buffer;
        var cols = terminal.Cols;
        var rows = terminal.Rows;
        var lines = new List<object>(rows);

        for (var r = 0; r < rows; r++)
        {
            var lineIndex = buffer.YDisp + r;
            BufferLine? line = lineIndex >= 0 && lineIndex < buffer.Lines.Length ? buffer.Lines[lineIndex] : null;
            var cells = new List<object>(cols);
            for (var c = 0; c < cols; c++)
            {
                if (line is null)
                {
                    cells.Add(new { c, chars = "", width = 1, fgMode = 0, fg = 0, bgMode = 0, bg = 0, flags = 0 });
                    continue;
                }

                var cd = line[c];
                var width = cd.Width;
                var chars = cd.Code == 0 ? "" : char.ConvertFromUtf32(cd.Code);
                // For wide-char spacer cells (width 0) xterm/headless reports empty chars/width 0.
                // Keep actual values to preserve fidelity.
                // Grid export uses the legacy 32-bit portion of the packed attribute.
                var attr = (int)cd.Attribute;
                var fgIndex = (attr >> 9) & 0x1ff;
                var bgIndex = attr & 0x1ff;
                var (fgMode, fg) = MapColor(fgIndex);
                var (bgMode, bg) = MapColor(bgIndex);
                var flags = MapFlags(attr);
                cells.Add(new { c, chars, width, fgMode, fg, bgMode, bg, flags });
            }

            lines.Add(new
            {
                row = r,
                isWrapped = line?.IsWrapped ?? false,
                cells
            });
        }

        return new
        {
            schemaVersion = 1,
            source = "XtermSharp.Net",
            input = inputName ?? "",
            cols,
            rows,
            cursorX = buffer.X,
            cursorY = buffer.Y,
            viewportY = buffer.YDisp,
            baseY = buffer.YBase,
            length = buffer.Lines.Length,
            lines
        };
    }

    public static string ToJson(object snapshot)
    {
        return JsonSerializer.Serialize(snapshot, new JsonSerializerOptions { WriteIndented = false });
    }
}
