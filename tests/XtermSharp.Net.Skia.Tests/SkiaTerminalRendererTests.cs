using System;
using System.IO;
using SkiaSharp;
using XtermSharp.Net;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Fonts;
using XtermSharp.Net.Skia.Rendering;

namespace XtermSharp.Net.Skia.Tests;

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
