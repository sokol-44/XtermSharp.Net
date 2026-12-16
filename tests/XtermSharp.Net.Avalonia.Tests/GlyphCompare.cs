using System;
using SkiaSharp;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Deterministic glyph comparison helpers for 1215/qA diagnostics.
/// Compares structural ink/luminance masks (not exact pixel hashes).
/// </summary>
internal static class GlyphCompare
{
    /// <summary>Counts pixels whose luminance exceeds the threshold.</summary>
    public static int CountLitPixels(SKBitmap bitmap, byte threshold = 60, int maxWidth = int.MaxValue, int maxHeight = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var lit = 0;
        var h = Math.Min(bitmap.Height, maxHeight);
        var w = Math.Min(bitmap.Width, maxWidth);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var px = bitmap.GetPixel(x, y);
                // Relative luminance approximation; enough for black-vs-glyph mask.
                var lum = (px.Red * 30 + px.Green * 59 + px.Blue * 11) / 100;
                if (lum > threshold)
                {
                    lit++;
                }
            }
        }

        return lit;
    }

    /// <summary>Computes per-row lit-pixel counts (ink profile) for coarse shape comparison.</summary>
    public static int[] RowInkProfile(SKBitmap bitmap, byte threshold = 60, int maxWidth = int.MaxValue, int maxHeight = int.MaxValue)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var h = Math.Min(bitmap.Height, maxHeight);
        var w = Math.Min(bitmap.Width, maxWidth);
        var rows = new int[h];
        for (var y = 0; y < h; y++)
        {
            var lit = 0;
            for (var x = 0; x < w; x++)
            {
                var px = bitmap.GetPixel(x, y);
                var lum = (px.Red * 30 + px.Green * 59 + px.Blue * 11) / 100;
                if (lum > threshold) lit++;
            }
            rows[y] = lit;
        }
        return rows;
    }

    /// <summary>Returns a simple diagnostic summary comparing two frames.</summary>
    public static string CompareSummary(SKBitmap expected, SKBitmap actual, byte threshold = 60)
    {
        ArgumentNullException.ThrowIfNull(expected);
        ArgumentNullException.ThrowIfNull(actual);
        var eLit = CountLitPixels(expected, threshold);
        var aLit = CountLitPixels(actual, threshold);
        var maxH = Math.Min(expected.Height, actual.Height);
        var maxW = Math.Min(expected.Width, actual.Width);
        var diffCells = 0;
        for (var y = 0; y < maxH; y++)
        {
            for (var x = 0; x < maxW; x++)
            {
                var e = expected.GetPixel(x, y);
                var a = actual.GetPixel(x, y);
                var eLitPx = ((e.Red * 30 + e.Green * 59 + e.Blue * 11) / 100) > threshold;
                var aLitPx = ((a.Red * 30 + a.Green * 59 + a.Blue * 11) / 100) > threshold;
                if (eLitPx != aLitPx) diffCells++;
            }
        }

        var total = Math.Max(1, maxW * maxH);
        var pct = diffCells * 100.0 / total;
        return $"lit expected={eLit} actual={aLit}; mask-diff={diffCells}/{total} ({pct:F2}%); size expected={expected.Width}x{expected.Height} actual={actual.Width}x{actual.Height}";
    }
}
