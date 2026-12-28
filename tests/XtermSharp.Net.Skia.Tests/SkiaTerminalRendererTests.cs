using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XtermSharp.Net;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Fonts;
using XtermSharp.Net.Skia.Rendering;

namespace XtermSharp.Net.Skia.Tests;

/// <summary>
/// Tests for Skia terminal renderer font metrics and rendering behavior.
/// </summary>
public class SkiaTerminalRendererTests
{
    [Fact]
    public void PrimaryFont_HasAsciiGlyphs_And_MetricsArePositive()
    {
        using var renderer = new SkiaTerminalRenderer(UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false), 14);

        Assert.True(renderer.CellWidth > 0);
        Assert.True(renderer.CellHeight > 0);
        Assert.True(renderer.BaselineOffset > 0);
        for (var c = '!'; c <= '~'; c++)
        {
            Assert.True(renderer.PrimaryHasGlyph(c), $"Primary font missing ASCII glyph U+{((int)c):X4} '{c}'");
        }
    }

    [Fact]
    public void FallbackPack_IsLazyLoaded_OnlyWhenNeeded()
    {
        var primaryLoads = 0;
        var fallbackLoads = 0;

        var primary = TerminalFontSource.FromStreamFactory(() =>
        {
            primaryLoads++;
            return OpenUniversalPrimary();
        });
        var fallback = TerminalFontSource.FromStreamFactory(() =>
        {
            fallbackLoads++;
            return OpenUniversalPrimary();
        });

        var config = new TerminalFontConfiguration(
            primary,
            new[]
            {
                new TerminalFontPack("symbols", new[] { fallback }, ranges: new[] { new TerminalUnicodeRange(0xE000, 0xF8FF) })
            },
            new TerminalFontFallbackOptions { UseOsFallback = false });

        using var renderer = new SkiaTerminalRenderer(config, 14);
        Assert.Equal(1, primaryLoads);
        Assert.Equal(0, fallbackLoads);

        // ASCII should resolve from primary and must not load fallback packs.
        _ = renderer.ResolveTypeface('A');
        Assert.Equal(0, fallbackLoads);
        Assert.Equal(0, renderer.LoadedFallbackSourceCount);

        // PUA char should trigger fallback pack load.
        _ = renderer.ResolveTypeface(0xE0B0);
        Assert.Equal(1, fallbackLoads);
        Assert.Equal(1, renderer.LoadedFallbackSourceCount);
    }

    [Fact]
    public void Render_DoesNotThrow_ForBasicBuffer()
    {
        using var renderer = new SkiaTerminalRenderer(UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false), 14);
        var terminal = new Terminal(null, new TerminalOptions { Cols = 10, Rows = 2, Scrollback = 0 });
        terminal.Feed("AB\nC");

        using var bitmap = new SKBitmap((int)(renderer.CellWidth * 10), (int)(renderer.CellHeight * 2));
        using var canvas = new SKCanvas(bitmap);
        var palette = new SKColor[256];
        for (var i = 0; i < 16; i++) palette[i] = SKColors.Gray;
        palette[0] = SKColors.Black;
        palette[7] = new SKColor(0xBB, 0xBB, 0xBB);

        renderer.Render(canvas, terminal, new TerminalRenderSnapshot
        {
            Colors = new TerminalColorContext
            {
                Palette = palette,
                Foreground = new SKColor(0xBB, 0xBB, 0xBB),
                Background = SKColors.Black,
                Cursor = SKColors.White,
                Selection = SKColors.Blue,
            },
            BlinkOn = true,
        });
    }

    [Fact]
    public void DefaultPacks_ResolveRepresentativeScriptsCjkAndEmoji()
    {
        using var renderer = new SkiaTerminalRenderer(UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false), 14);

        // Thai, Cherokee, Mongolian
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x0E01)); // Thai Ko Kai
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x13A0)); // Cherokee A
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x1820)); // Mongolian A

        // CJK/Hiragana/Katakana/Hangul from JP pack
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x3042)); // Hiragana A
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x30A2)); // Katakana A
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x6F22)); // CJK Han
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0xAC00)); // Hangul Syllable Ga

        // Emoji
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x1F600)); // 😀
    }

    [Fact]
    public void UnderlineStyles_DrawDistinctInk()
    {
        var none = MeasureUnderline("");
        var single = MeasureUnderline("\x1b[4m");
        var doubled = MeasureUnderline("\x1b[4:2m");
        var curly = MeasureUnderline("\x1b[4:3m");
        var dotted = MeasureUnderline("\x1b[4:4m");
        var dashed = MeasureUnderline("\x1b[4:5m");

        Assert.Equal(0, none.Pixels);
        Assert.True(single.Pixels > 0);
        Assert.True(doubled.Rows > single.Rows, $"double rows {doubled.Rows} <= single rows {single.Rows}");
        Assert.True(curly.MaxY > single.MaxY, "curly underline should oscillate below the single line");
        Assert.True(dotted.Pixels < single.Pixels);
        Assert.True(dashed.Pixels < single.Pixels);
        Assert.True(dashed.Pixels > dotted.Pixels);
    }

    [Fact]
    public void UnderlineColor_FromSgr58_IsResolvedFromPalette()
    {
        var palette = DefaultPalette();
        palette[1] = new SKColor(255, 0, 0);
        var ink = MeasureUnderline("\x1b[4;58;5;1m", palette);
        Assert.True(ink.Pixels > 0);

        using var renderer = CreateRenderer();
        using var bitmap = RenderInput(renderer, "\x1b[4;58;5;1m", palette);
        var bandTop = BandTop(renderer);
        var maxRed = 0;
        for (var y = bandTop; y < (int)renderer.CellHeight; y++)
        {
            for (var x = 0; x < (int)renderer.CellWidth; x++)
            {
                var c = bitmap.GetPixel(x, y);
                if (c == SKColors.Black)
                {
                    continue;
                }
                Assert.True(c.Red >= c.Green && c.Red >= c.Blue, $"underline pixel not red: {c}");
                maxRed = Math.Max(maxRed, c.Red);
            }
        }
        Assert.True(maxRed > 100, $"underline never reached red (max red {maxRed})");
    }

    private static SkiaTerminalRenderer CreateRenderer() =>
        new(UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false), 14);

    private static int BandTop(SkiaTerminalRenderer renderer) => (int)renderer.BaselineOffset + 2;

    private static SKColor[] DefaultPalette()
    {
        var palette = new SKColor[256];
        for (var i = 0; i < palette.Length; i++)
        {
            palette[i] = SKColors.Gray;
        }
        palette[0] = SKColors.Black;
        palette[7] = new SKColor(0xBB, 0xBB, 0xBB);
        return palette;
    }

    private static SKBitmap RenderInput(SkiaTerminalRenderer renderer, string input, SKColor[]? palette = null)
    {
        var terminal = new Terminal(null, new TerminalOptions { Cols = 2, Rows = 1, Scrollback = 0 });
        terminal.Feed("\x1b[?25l" + input + "A"); // hide cursor, then print one cell
        var bitmap = new SKBitmap((int)(renderer.CellWidth * 2), (int)renderer.CellHeight);
        using var canvas = new SKCanvas(bitmap);
        renderer.Render(canvas, terminal, new TerminalRenderSnapshot
        {
            Colors = new TerminalColorContext
            {
                Palette = palette ?? DefaultPalette(),
                Foreground = SKColors.White,
                Background = SKColors.Black,
                Cursor = SKColors.White,
                Selection = SKColors.Blue,
            },
            BlinkOn = true,
        });
        return bitmap;
    }

    private readonly record struct UnderlineInk(int Pixels, int Rows, int MinY, int MaxY);

    private static UnderlineInk MeasureUnderline(string input, SKColor[]? palette = null)
    {
        using var renderer = CreateRenderer();
        using var bitmap = RenderInput(renderer, input, palette);
        var rows = new HashSet<int>();
        var pixels = 0;
        var minY = int.MaxValue;
        var maxY = -1;
        for (var y = BandTop(renderer); y < (int)renderer.CellHeight; y++)
        {
            for (var x = 0; x < (int)renderer.CellWidth; x++)
            {
                if (bitmap.GetPixel(x, y) == SKColors.Black)
                {
                    continue;
                }
                pixels++;
                rows.Add(y);
                minY = Math.Min(minY, y);
                maxY = Math.Max(maxY, y);
            }
        }
        return new UnderlineInk(pixels, rows.Count, minY == int.MaxValue ? 0 : minY, maxY);
    }

    private static Stream OpenUniversalPrimary()
    {
        var asm = typeof(UniversalTerminalFonts).Assembly;
        var stream = asm.GetManifestResourceStream("XtermSharp.Net.Fonts.Universal.Assets.term-base.ttf")
            ?? asm.GetManifestResourceStream("XtermSharp.Net.Fonts.Universal.Assets.DejaVuSansMono.ttf");
        if (stream is null)
        {
            throw new InvalidOperationException("Missing embedded term-base.ttf");
        }

        return stream;
    }
}


