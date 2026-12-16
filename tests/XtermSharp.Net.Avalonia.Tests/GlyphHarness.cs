using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using SkiaSharp;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Minimal deterministic glyph comparison/report helper for work item 1215.
/// Produces agent-readable JSON and human-readable ASCII diagnostics.
/// </summary>
internal static class GlyphHarness
{
    internal sealed record InkMetrics(
        int RefInkPixels,
        int ActualInkPixels,
        int MaskDifferentPixels,
        int ComparedPixels,
        double TolerantMatchPct,
        int[] LuminanceDeltaHistogram);

    internal sealed record CaseReport(
        int SchemaVersion,
        string CaseId,
        string Fixture,
        string Class,
        string Status,
        object Checks,
        object Metrics,
        string[] Notes,
        object Artifacts);

    public static int Luminance(SKColor px) => (px.Red * 30 + px.Green * 59 + px.Blue * 11) / 100;

    public static bool IsLit(SKColor px, byte threshold) => Luminance(px) > threshold;

    public static SKRectI InkBounds(SKBitmap bitmap, byte threshold)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        int minX = bitmap.Width, minY = bitmap.Height, maxX = -1, maxY = -1;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                if (!IsLit(bitmap.GetPixel(x, y), threshold)) continue;
                if (x < minX) minX = x;
                if (y < minY) minY = y;
                if (x > maxX) maxX = x;
                if (y > maxY) maxY = y;
            }
        }

        if (maxX < minX || maxY < minY) return SKRectI.Empty;
        return new SKRectI(minX, minY, maxX + 1, maxY + 1);
    }

    public static SKBitmap CropToInkBounds(SKBitmap bitmap, byte threshold, int padding = 1)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var bounds = InkBounds(bitmap, threshold);
        if (bounds.IsEmpty) return new SKBitmap(Math.Max(1, Math.Min(bitmap.Width, 1)), Math.Max(1, Math.Min(bitmap.Height, 1)));
        var left = Math.Max(0, bounds.Left - padding);
        var top = Math.Max(0, bounds.Top - padding);
        var right = Math.Min(bitmap.Width, bounds.Right + padding);
        var bottom = Math.Min(bitmap.Height, bounds.Bottom + padding);
        var rect = new SKRectI(left, top, right, bottom);
        var dst = new SKBitmap(rect.Width, rect.Height);
        using var canvas = new SKCanvas(dst);
        canvas.Clear(SKColors.Black);
        canvas.DrawBitmap(bitmap, rect, new SKRect(0, 0, rect.Width, rect.Height));
        return dst;
    }

    public static InkMetrics CompareInk(SKBitmap reference, SKBitmap actual, byte threshold = 60)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(actual);
        var w = Math.Min(reference.Width, actual.Width);
        var h = Math.Min(reference.Height, actual.Height);
        var refInk = 0;
        var actInk = 0;
        var diff = 0;
        var hist = new int[5]; // 0,1-15,16-63,64-127,128-255
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var rl = Luminance(reference.GetPixel(x, y));
                var al = Luminance(actual.GetPixel(x, y));
                var rLit = rl > threshold;
                var aLit = al > threshold;
                if (rLit) refInk++;
                if (aLit) actInk++;
                if (rLit != aLit) diff++;
                var d = Math.Abs(rl - al);
                hist[Bucket(d)]++;
            }
        }

        var total = Math.Max(1, w * h);
        var matchPct = (total - diff) * 100.0 / total;
        return new InkMetrics(refInk, actInk, diff, total, matchPct, hist);
    }

    private static int Bucket(int delta)
    {
        if (delta <= 0) return 0;
        if (delta <= 15) return 1;
        if (delta <= 63) return 2;
        if (delta <= 127) return 3;
        return 4;
    }

    /// <summary>
    /// Simple 16x16 gradient hash (dHash-style) over a normalized grayscale/ink image.
    /// Secondary signal only; use after structural gates.
    /// </summary>
    public static ulong GradientHash16x16(SKBitmap bitmap, byte threshold = 60)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        using var scaled = new SKBitmap(new SKImageInfo(17, 16));
        var ok = bitmap.ScalePixels(scaled, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None));
        if (!ok) return 0;
        ulong hash = 0;
        var bit = 0;
        for (var y = 0; y < 16; y++)
        {
            for (var x = 0; x < 16; x++)
            {
                var left = Luminance(scaled.GetPixel(x, y));
                var right = Luminance(scaled.GetPixel(x + 1, y));
                // Normalize to binary-ish by thresholding noise floor.
                var l = left > threshold ? left : 0;
                var r = right > threshold ? right : 0;
                if (l > r) hash |= 1UL << bit;
                bit++;
                if (bit >= 64) return hash;
            }
        }
        return hash;
    }

    public static int HammingDistance(ulong a, ulong b)
    {
        var v = a ^ b;
        var count = 0;
        while (v != 0)
        {
            count += (int)(v & 1);
            v >>= 1;
        }
        return count;
    }

    public static string RenderAsciiDiff(SKBitmap reference, SKBitmap actual, byte threshold = 60, int maxWidth = 80, int maxHeight = 24)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentNullException.ThrowIfNull(actual);
        var w = Math.Min(Math.Min(reference.Width, actual.Width), maxWidth);
        var h = Math.Min(Math.Min(reference.Height, actual.Height), maxHeight);
        var sb = new StringBuilder();
        sb.AppendLine($"ASCII DIFF (actual-vs-ref, . same, # changed, @ lit->unlit, + unlit->lit) {w}x{h}");
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var rLit = IsLit(reference.GetPixel(x, y), threshold);
                var aLit = IsLit(actual.GetPixel(x, y), threshold);
                sb.Append((rLit, aLit) switch
                {
                    (false, false) => '.',
                    (true, true) => '#',
                    (true, false) => '@',
                    (false, true) => '+',
                });
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    public static string RenderInkProfileAscii(SKBitmap bitmap, byte threshold = 60, int maxWidth = 80, int maxHeight = 24)
    {
        ArgumentNullException.ThrowIfNull(bitmap);
        var w = Math.Min(bitmap.Width, maxWidth);
        var h = Math.Min(bitmap.Height, maxHeight);
        var sb = new StringBuilder();
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var lum = Luminance(bitmap.GetPixel(x, y));
                sb.Append(lum <= threshold ? ' ' : lum < 128 ? '░' : lum < 192 ? '▒' : '█');
            }
            sb.AppendLine();
        }
        return sb.ToString();
    }

    public static string ToJsonLine(object report)
    {
        return "JSON: " + JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false
        });
    }

    public static string HumanSummary(string caseId, string status, InkMetrics ink, string? note = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"CASE {caseId} [{status}]");
        sb.AppendLine($"  ink: ref={ink.RefInkPixels} actual={ink.ActualInkPixels} diff={ink.MaskDifferentPixels}/{ink.ComparedPixels} match={ink.TolerantMatchPct:F2}%");
        sb.AppendLine($"  lumDeltaHist[0,1-15,16-63,64-127,128-255]=[{string.Join(",", ink.LuminanceDeltaHistogram)}]");
        if (!string.IsNullOrWhiteSpace(note)) sb.AppendLine($"  note: {note}");
        return sb.ToString();
    }

    public static string? ResolveRepoFile(string relativeFromRepoRoot)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            dir = dir.Parent;
        var root = dir?.FullName;
        if (root is null) return null;
        var candidate = Path.Combine(root, relativeFromRepoRoot.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(candidate) ? candidate : null;
    }
}
