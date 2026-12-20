using System;
using System.Collections.Generic;
using SkiaSharp;

namespace XtermSharp.Net.Skia.Rendering;

/// <summary>Resolved colors for one rendered frame.</summary>
public sealed class TerminalColorContext
{
    /// <summary>256-color palette.</summary>
    public required SKColor[] Palette { get; init; }

    /// <summary>Default foreground.</summary>
    public required SKColor Foreground { get; init; }

    /// <summary>Default background.</summary>
    public required SKColor Background { get; init; }

    /// <summary>Cursor color.</summary>
    public required SKColor Cursor { get; init; }

    /// <summary>Selection background color.</summary>
    public required SKColor Selection { get; init; }

    /// <summary>Maps an SGR color index to a concrete color.</summary>
    public SKColor Resolve(int index, bool isForeground)
        => index switch
        {
            256 => isForeground ? Foreground : Background, // Renderer.DefaultColor
            257 => isForeground ? Background : Foreground, // Renderer.InvertedDefaultColor
            >= 0 and < 256 when index < Palette.Length => Palette[index],
            _ => isForeground ? Foreground : Background
        };
}

/// <summary>
/// Per-frame render inputs that are not owned by the terminal buffer.
/// </summary>
public sealed class TerminalRenderSnapshot
{
    /// <summary>Frame colors.</summary>
    public required TerminalColorContext Colors { get; init; }

    /// <summary>Whether selection is active.</summary>
    public bool SelectionActive { get; init; }

    /// <summary>Selection start (row, col) in buffer coordinates.</summary>
    public (int Row, int Col) SelectionStart { get; init; }

    /// <summary>Selection end (row, col) in buffer coordinates (exclusive end col).</summary>
    public (int Row, int Col) SelectionEnd { get; init; }

    /// <summary>Search highlight ranges per match; each entry is a list of (row,startCol,endCol) spans.</summary>
    public IReadOnlyList<IReadOnlyList<(int Row, int StartCol, int EndCol)>> SearchHighlights { get; init; }
        = Array.Empty<IReadOnlyList<(int Row, int StartCol, int EndCol)>>();

    /// <summary>Index of current search match in <see cref="SearchHighlights"/>, or -1.</summary>
    public int CurrentSearchMatchIndex { get; init; } = -1;

    /// <summary>Normal search match color.</summary>
    public SKColor SearchMatchColor { get; init; } = new SKColor(0x51, 0x5C, 0x2B);

    /// <summary>Current search match color.</summary>
    public SKColor SearchCurrentColor { get; init; } = new SKColor(0xA8, 0x7F, 0x1F);

    /// <summary>Current blink phase; false hides blinked text/cursor when applicable.</summary>
    public bool BlinkOn { get; init; } = true;
}
