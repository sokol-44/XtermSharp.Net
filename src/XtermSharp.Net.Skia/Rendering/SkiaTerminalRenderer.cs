using System;
using System.Collections.Generic;
using SkiaSharp;
using XtermSharp.Net;
using XtermSharp.Net.Skia.Fonts;

namespace XtermSharp.Net.Skia.Rendering;

/// <summary>
/// Framework-neutral Skia renderer for XtermSharp.Net terminals.
/// Owns font/metrics/glyph resolution and paints terminal cells onto an <see cref="SKCanvas"/>.
/// </summary>
public sealed class SkiaTerminalRenderer : IDisposable
{
    private readonly TerminalGlyphResolver _resolver;
    private readonly Dictionary<SKTypeface, SKFont> _fonts = new();
    private readonly SKPaint _textPaint = new() { IsAntialias = true };
    private readonly SKPaint _fillPaint = new() { IsAntialias = false };
    private readonly TerminalFontConfiguration _configuration;
    private bool _disposed;

    /// <summary>Creates a renderer and loads the primary font (metrics are locked to primary).</summary>
    public SkiaTerminalRenderer(TerminalFontConfiguration configuration, float fontSize)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        if (fontSize <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(fontSize));
        }

        FontSize = fontSize;
        _resolver = new TerminalGlyphResolver(configuration);
        PrimaryTypeface = _resolver.PrimaryTypeface;
        PrimaryFont = GetOrCreateFont(PrimaryTypeface);

        PrimaryFont.GetFontMetrics(out var m);
        CellWidth = MathF.Ceiling(MathF.Max(1, PrimaryFont.MeasureText("M")));
        CellHeight = MathF.Ceiling(MathF.Max(1, m.Descent - m.Ascent + m.Leading));
        BaselineOffset = MathF.Ceiling(-m.Ascent);
    }

    /// <summary>Primary typeface (metrics source).</summary>
    internal SKTypeface PrimaryTypeface { get; }

    /// <summary>Primary font.</summary>
    internal SKFont PrimaryFont { get; }

    /// <summary>Font size in pixels/points used for SKFont.</summary>
    public float FontSize { get; }

    /// <summary>Cell width in pixels (locked to primary font).</summary>
    public float CellWidth { get; }

    /// <summary>Cell height in pixels (locked to primary font).</summary>
    public float CellHeight { get; }

    /// <summary>Baseline offset from cell top in pixels (locked to primary font).</summary>
    public float BaselineOffset { get; }

    /// <summary>Number of fallback pack sources loaded (lazy-load diagnostic).</summary>
    public int LoadedFallbackSourceCount => _resolver.LoadedFallbackSourceCount;

    /// <summary>Resolves a codepoint to a typeface (primary or fallback). Internal for tests.</summary>
    internal SKTypeface ResolveTypeface(int codePoint) => _resolver.Resolve(codePoint);

    /// <summary>Returns true when the primary typeface has a glyph for <paramref name="codePoint"/>.</summary>
    public bool PrimaryHasGlyph(int codePoint) => TerminalGlyphResolver.HasGlyph(PrimaryTypeface, codePoint);

    /// <summary>
    /// Renders the visible terminal buffer onto <paramref name="canvas"/>.
    /// Caller is responsible for locking the terminal while rendering.
    /// </summary>
    public void Render(SKCanvas canvas, Terminal terminal, TerminalRenderSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(terminal);
        ArgumentNullException.ThrowIfNull(snapshot);

        var buffer = (Buffer)terminal.Buffer;
        var cols = terminal.Cols;
        var rows = terminal.Rows;
        var cw = CellWidth;
        var ch = CellHeight;

        var colors = snapshot.Colors;
        canvas.Clear(colors.Background);

        var selActive = snapshot.SelectionActive;
        var selStart = snapshot.SelectionStart;
        var selEnd = snapshot.SelectionEnd;
        var highlights = snapshot.SearchHighlights;
        var currentMatchIndex = snapshot.CurrentSearchMatchIndex;

        for (var row = 0; row < rows; row++)
        {
            var lineIndex = buffer.YDisp + row;
            if (lineIndex < 0 || lineIndex >= buffer.Lines.Length)
            {
                continue;
            }

            var line = buffer.Lines[lineIndex];
            if (line is null)
            {
                continue;
            }

            var y = row * ch;
            var lineLen = line.Length;

            // Pass 1: backgrounds.
            var runStart = 0;
            var runColor = CellBackground(lineLen > 0 ? line[0] : default, selActive, lineIndex, 0, selStart, selEnd, colors);
            for (var col = 1; col <= cols; col++)
            {
                var color = col < cols
                    ? CellBackground(col < lineLen ? line[col] : default, selActive, lineIndex, col, selStart, selEnd, colors)
                    : (SKColor?)null;
                if (color != runColor || col == cols)
                {
                    if (runColor is { } bg && bg != colors.Background)
                    {
                        _fillPaint.Color = bg;
                        canvas.DrawRect(runStart * cw, y, (col - runStart) * cw, ch, _fillPaint);
                    }

                    runStart = col;
                    runColor = color;
                }
            }

            // Pass 1.5: search highlights.
            DrawSearchHighlights(canvas, snapshot, highlights, currentMatchIndex, lineIndex, y, cw, ch);

            // Pass 2: glyphs.
            var textStart = 0;
            var runAttr = lineLen > 0 ? line[0].Attribute : 0L;
            var runChars = new List<RuneCell>(cols);
            for (var col = 0; col <= cols; col++)
            {
                var cell = col < cols && col < lineLen ? line[col] : default;
                var attr = col < cols ? cell.Attribute : -1L;
                var isSpacer = col < cols && cell.Width == 0;
                var isWide = col < cols && cell.Width == 2;

                if (attr != runAttr || isWide || col == cols)
                {
                    if (runChars.Count > 0)
                    {
                        DrawGlyphRun(canvas, runChars, textStart, y, runAttr, colors, snapshot.BlinkOn);
                        runChars.Clear();
                    }

                    textStart = col;
                    runAttr = attr;
                }

                if (col < cols && !isSpacer)
                {
                    // Null/space: keep alignment but do not draw glyph ink.
                    var code = cell.Code == 0 ? 32 : cell.Code;
                    var cells = Math.Max(1, cell.Width == 0 ? 1 : cell.Width);
                    runChars.Add(new RuneCell(code, cells, col));

                    if (isWide)
                    {
                        DrawGlyphRun(canvas, runChars, textStart, y, runAttr, colors, snapshot.BlinkOn);
                        runChars.Clear();
                        textStart = col + 2;
                    }
                }
            }
        }

        // Pass 3: cursor.
        DrawCursor(canvas, terminal, buffer, cols, rows, colors, snapshot.BlinkOn);
    }

    private void DrawSearchHighlights(
        SKCanvas canvas,
        TerminalRenderSnapshot snapshot,
        IReadOnlyList<IReadOnlyList<(int Row, int StartCol, int EndCol)>> highlights,
        int currentMatchIndex,
        int lineIndex,
        float y,
        float cw,
        float ch)
    {
        for (var mi = 0; mi < highlights.Count; mi++)
        {
            foreach (var (hRow, hStart, hEnd) in highlights[mi])
            {
                if (hRow != lineIndex)
                {
                    continue;
                }

                var c = mi == currentMatchIndex ? snapshot.SearchCurrentColor : snapshot.SearchMatchColor;
                _fillPaint.Color = c.WithAlpha(140);
                canvas.DrawRect(hStart * cw, y, (hEnd - hStart) * cw, ch, _fillPaint);
            }
        }
    }

    private void DrawGlyphRun(SKCanvas canvas, List<RuneCell> chars, int startCol, float y, long attribute, TerminalColorContext colors, bool blinkOn)
    {
        var flags = (FLAGS)((attribute >> 18) & 0xff);
        if (flags.HasFlag(FLAGS.INVISIBLE))
        {
            return;
        }

        if (flags.HasFlag(FLAGS.BLINK) && !blinkOn)
        {
            return;
        }

        var fgIndex = (int)((attribute >> 9) & 0x1FF);
        var bgIndex = (int)(attribute & 0x1FF);
        var fg = flags.HasFlag(FLAGS.INVERSE)
            ? colors.Resolve(bgIndex, isForeground: false)
            : colors.Resolve(fgIndex, isForeground: true);
        if (flags.HasFlag(FLAGS.DIM))
        {
            fg = fg.WithAlpha(160);
        }

        _textPaint.Color = fg;
        _textPaint.IsStroke = false;
        _textPaint.StrokeWidth = 0;
        _textPaint.PathEffect = null;

        var baselineY = y + BaselineOffset;
        var underlineStyle = CharacterAttribute.GetUnderlineStyle(attribute);
        var underlineColorIndex = CharacterAttribute.GetUnderlineColorIndex(attribute);
        var underline = flags.HasFlag(FLAGS.UNDERLINE) || underlineStyle != UnderlineStyle.None;
        var crossed = flags.HasFlag(FLAGS.CrossedOut);
        var bold = flags.HasFlag(FLAGS.BOLD);
        var italic = flags.HasFlag(FLAGS.ITALIC);

        foreach (var c in chars)
        {
            if (c.CodePoint == 32)
            {
                continue;
            }

            var x = c.Column * CellWidth;
            var widthPx = c.CellWidth * CellWidth;

            // Procedural box/block/Powerline for stable seams.
            if (TryDrawProcedural(canvas, c.CodePoint, x, y, widthPx, CellHeight, fg))
            {
                continue;
            }

            var typeface = _resolver.Resolve(c.CodePoint);
            var hasGlyph = TerminalGlyphResolver.HasGlyph(typeface, c.CodePoint);
            var font = GetOrCreateFont(typeface);
            font.Embolden = bold;
            font.SkewX = italic ? -0.2f : 0f;

            if (!hasGlyph)
            {
                // Placeholder occupies only the first cell; spacer cell must remain blank.
                DrawMissingGlyphPlaceholder(canvas, x, y, MathF.Min(widthPx, CellWidth), CellHeight, fg);
                continue;
            }

            var glyph = char.ConvertFromUtf32(c.CodePoint);
            // Measure and clamp/center to the cell span (1 or 2 cells).
            var measured = font.MeasureText(glyph);
            if (measured > widthPx && measured > 0)
            {
                canvas.Save();
                canvas.ClipRect(new SKRect(x, y, x + widthPx, y + CellHeight));
                var scale = widthPx / measured;
                canvas.Translate(x, baselineY);
                canvas.Scale(scale, 1f);
                _textPaint.IsStroke = false;
                canvas.DrawText(glyph, 0, 0, font, _textPaint);
                canvas.Restore();
            }
            else
            {
                var drawX = x + MathF.Max(0, (widthPx - measured) / 2f);
                _textPaint.IsStroke = false;
                canvas.DrawText(glyph, drawX, baselineY, font, _textPaint);
            }
        }

        var runX = startCol * CellWidth;
        var totalCells = 0;
        for (var i = 0; i < chars.Count; i++)
        {
            totalCells += chars[i].CellWidth;
        }
        var runWidth = totalCells * CellWidth;

        if (underline)
        {
            DrawUnderline(canvas, runX, runWidth, baselineY, underlineStyle, underlineColorIndex, fg, colors);
        }

        if (crossed)
        {
            _textPaint.IsStroke = true;
            _textPaint.StrokeWidth = 1;
            canvas.DrawLine(runX, y + CellHeight / 2, runX + runWidth, y + CellHeight / 2, _textPaint);
        }

        _textPaint.IsStroke = false;
        _textPaint.StrokeWidth = 0;
        _textPaint.PathEffect = null;
    }

    private void DrawUnderline(SKCanvas canvas, float x, float width, float baselineY,
        UnderlineStyle style, int underlineColorIndex, SKColor fg, TerminalColorContext colors)
    {
        var color = underlineColorIndex == CharacterAttribute.DefaultUnderlineColor
            ? fg
            : colors.Resolve(underlineColorIndex, isForeground: true);

        _textPaint.IsStroke = true;
        _textPaint.Color = color;
        _textPaint.StrokeWidth = 1;
        _textPaint.PathEffect = null;

        var y = baselineY + 2;
        switch (style)
        {
            case UnderlineStyle.Double:
                canvas.DrawLine(x, y, x + width, y, _textPaint);
                canvas.DrawLine(x, y + 2, x + width, y + 2, _textPaint);
                break;
            case UnderlineStyle.Curly:
                using (var path = new SKPath())
                {
                    var amplitude = 1.5f;
                    var period = MathF.Max(4f, CellWidth / 2f);
                    path.MoveTo(x, y);
                    var up = true;
                    for (var px = x; px < x + width; px += period)
                    {
                        var next = MathF.Min(px + period, x + width);
                        path.QuadTo((px + next) / 2f, y + (up ? -amplitude : amplitude), next, y);
                        up = !up;
                    }
                    canvas.DrawPath(path, _textPaint);
                }
                break;
            case UnderlineStyle.Dotted:
                DrawDashedUnderline(canvas, x, width, y, new[] { 1f, 2f });
                break;
            case UnderlineStyle.Dashed:
                DrawDashedUnderline(canvas, x, width, y, new[] { 4f, 2f });
                break;
            default: // Single (and legacy UNDERLINE flag without a style)
                canvas.DrawLine(x, y, x + width, y, _textPaint);
                break;
        }

        _textPaint.PathEffect = null;
        _textPaint.IsStroke = false;
        _textPaint.StrokeWidth = 0;
    }

    private void DrawDashedUnderline(SKCanvas canvas, float x, float width, float y, float[] intervals)
    {
        using var effect = SKPathEffect.CreateDash(intervals, 0f);
        _textPaint.PathEffect = effect;
        canvas.DrawLine(x, y, x + width, y, _textPaint);
        _textPaint.PathEffect = null;
    }

    private static bool IsBoxOrBlock(int codePoint)
        => (codePoint >= 0x2500 && codePoint <= 0x259F) // box drawing + block elements
        || (codePoint >= 0x2580 && codePoint <= 0x259F)
        || (codePoint >= 0x1FB00 && codePoint <= 0x1FBFF); // symbols for legacy computing (sextants etc.)

    private bool TryDrawProcedural(SKCanvas canvas, int codePoint, float x, float y, float width, float height, SKColor color)
    {
        if (!IsBoxOrBlock(codePoint))
        {
            return false;
        }

        _fillPaint.Color = color;
        var w = width;
        var h = height;
        // Pixel-snapped line thickness.
        var t = MathF.Max(1f, MathF.Round(MathF.Min(w, h) / 8f));
        var cx = x + MathF.Floor(w / 2f);
        var cy = y + MathF.Floor(h / 2f);
        var left = x;
        var right = x + w;
        var top = y;
        var bottom = y + h;
        var midX = cx;
        var midY = cy;

        // Horizontal/vertical line helpers with 1px overlap to avoid seams.
        void H(float y0, float x0, float x1, float th)
        {
            var yy = MathF.Floor(y0 - th / 2f);
            canvas.DrawRect(x0, yy, MathF.Max(0, x1 - x0), th, _fillPaint);
        }
        void V(float x0, float y0, float y1, float th)
        {
            var xx = MathF.Floor(x0 - th / 2f);
            canvas.DrawRect(xx, y0, th, MathF.Max(0, y1 - y0), _fillPaint);
        }

        switch (codePoint)
        {
            case 0x2500: // ─ light horizontal
                H(midY, left, right + 1, t); return true;
            case 0x2501: // ━ heavy horizontal
                H(midY, left, right + 1, t * 2); return true;
            case 0x2502: // │ light vertical
                V(midX, top, bottom + 1, t); return true;
            case 0x2503: // ┃ heavy vertical
                V(midX, top, bottom + 1, t * 2); return true;
            case 0x250C: // ┌
                H(midY, midX, right + 1, t); V(midX, midY, bottom + 1, t); return true;
            case 0x2510: // ┐
                H(midY, left, midX + t, t); V(midX, midY, bottom + 1, t); return true;
            case 0x2514: // └
                H(midY, midX, right + 1, t); V(midX, top, midY + t, t); return true;
            case 0x2518: // ┘
                H(midY, left, midX + t, t); V(midX, top, midY + t, t); return true;
            case 0x251C: // ├
                V(midX, top, bottom + 1, t); H(midY, midX, right + 1, t); return true;
            case 0x2524: // ┤
                V(midX, top, bottom + 1, t); H(midY, left, midX + t, t); return true;
            case 0x252C: // ┬
                H(midY, left, right + 1, t); V(midX, midY, bottom + 1, t); return true;
            case 0x2534: // ┴
                H(midY, left, right + 1, t); V(midX, top, midY + t, t); return true;
            case 0x253C: // ┼
                H(midY, left, right + 1, t); V(midX, top, bottom + 1, t); return true;
            case 0x2588: // full block
                canvas.DrawRect(left, top, w, h, _fillPaint); return true;
            case 0x2580: // upper half
                canvas.DrawRect(left, top, w, MathF.Ceiling(h / 2f), _fillPaint); return true;
            case 0x2584: // lower half
                canvas.DrawRect(left, top + MathF.Floor(h / 2f), w, MathF.Ceiling(h / 2f), _fillPaint); return true;
            case 0x258C: // left half
                canvas.DrawRect(left, top, MathF.Ceiling(w / 2f), h, _fillPaint); return true;
            case 0x2590: // right half
                canvas.DrawRect(left + MathF.Floor(w / 2f), top, MathF.Ceiling(w / 2f), h, _fillPaint); return true;
            case 0x2591: // light shade
                _fillPaint.Color = color.WithAlpha(64); canvas.DrawRect(left, top, w, h, _fillPaint); return true;
            case 0x2592: // medium shade
                _fillPaint.Color = color.WithAlpha(128); canvas.DrawRect(left, top, w, h, _fillPaint); return true;
            case 0x2593: // dark shade
                _fillPaint.Color = color.WithAlpha(192); canvas.DrawRect(left, top, w, h, _fillPaint); return true;
            default:
                // For other box/block chars, fall back to font glyph.
                return false;
        }
    }

    private void DrawMissingGlyphPlaceholder(SKCanvas canvas, float x, float y, float width, float height, SKColor color)
    {
        // Deterministic placeholder: hollow rectangle, no tofu from font.
        _textPaint.IsStroke = true;
        _textPaint.StrokeWidth = 1;
        _textPaint.Color = color.WithAlpha(160);
        var inset = MathF.Max(1, MathF.Round(width * 0.15f));
        canvas.DrawRect(x + inset, y + inset, MathF.Max(1, width - inset * 2), MathF.Max(1, height - inset * 2), _textPaint);
        _textPaint.IsStroke = false;
    }

    private void DrawCursor(SKCanvas canvas, Terminal terminal, Buffer buffer, int cols, int rows, TerminalColorContext colors, bool blinkOn)
    {
        if (terminal.CursorHidden)
        {
            return;
        }

        var cursorRow = buffer.Y + buffer.YBase - buffer.YDisp;
        if (cursorRow < 0 || cursorRow >= rows)
        {
            return;
        }

        var style = terminal.CursorStyle;
        var blinking = style is CursorStyle.BlinkBlock or CursorStyle.BlinkUnderline or CursorStyle.BlinkingBar;
        if (blinking && !blinkOn)
        {
            return;
        }

        var x = Math.Min(buffer.X, cols - 1) * CellWidth;
        var y = cursorRow * CellHeight;
        _fillPaint.Color = colors.Cursor.WithAlpha(180);

        switch (style)
        {
            case CursorStyle.BlinkUnderline or CursorStyle.SteadyUnderline:
                canvas.DrawRect(x, y + CellHeight - 2, CellWidth, 2, _fillPaint);
                break;
            case CursorStyle.BlinkingBar or CursorStyle.SteadyBar:
                canvas.DrawRect(x, y, 2, CellHeight, _fillPaint);
                break;
            default:
                canvas.DrawRect(x, y, CellWidth, CellHeight, _fillPaint);
                break;
        }
    }

    private static SKColor? CellBackground(CharData cell, bool selActive, int lineIndex, int col,
        (int Row, int Col) selStart, (int Row, int Col) selEnd, TerminalColorContext colors)
    {
        if (selActive && InSelection(lineIndex, col, selStart, selEnd))
        {
            return colors.Selection;
        }

        var flags = (FLAGS)((cell.Attribute >> 18) & 0xff);
        var bg = (int)(cell.Attribute & 0x1FF);
        var fg = (int)((cell.Attribute >> 9) & 0x1FF);
        if (flags.HasFlag(FLAGS.INVERSE))
        {
            return colors.Resolve(fg, isForeground: true);
        }

        if (bg == 256) // Renderer.DefaultColor
        {
            return null;
        }

        return colors.Resolve(bg, isForeground: false);
    }

    private static bool InSelection(int row, int col, (int Row, int Col) start, (int Row, int Col) end)
    {
        if (row < start.Row || row > end.Row)
        {
            return false;
        }

        if (start.Row == end.Row)
        {
            return col >= start.Col && col < end.Col;
        }

        if (row == start.Row)
        {
            return col >= start.Col;
        }

        if (row == end.Row)
        {
            return col < end.Col;
        }

        return true;
    }

    private SKFont GetOrCreateFont(SKTypeface typeface)
    {
        if (_fonts.TryGetValue(typeface, out var font))
        {
            return font;
        }

        font = new SKFont(typeface, FontSize) { LinearMetrics = true };
        _fonts[typeface] = font;
        return font;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var font in _fonts.Values)
        {
            font.Dispose();
        }

        _fonts.Clear();
        _textPaint.Dispose();
        _fillPaint.Dispose();
        _resolver.Dispose();
    }

    private readonly record struct RuneCell(int CodePoint, int CellWidth, int Column);
}
