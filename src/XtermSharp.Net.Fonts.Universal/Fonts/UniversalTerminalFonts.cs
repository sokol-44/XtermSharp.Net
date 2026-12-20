using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using XtermSharp.Net.Skia.Fonts;

namespace XtermSharp.Net.Fonts.Universal;

/// <summary>
/// Default embedded font packs for XtermSharp.Net terminals.
/// Provides no-IO accessors (embedded resource bytes/streams).
/// </summary>
public static class UniversalTerminalFonts
{
    private const string BaseResource = "XtermSharp.Net.Fonts.Universal.Assets.DejaVuSansMono.ttf";
    private const string SymbolsResource = "XtermSharp.Net.Fonts.Universal.Assets.SymbolsNerdFontMono-Regular.ttf";

    /// <summary>Gets the default primary font source (DejaVu Sans Mono).</summary>
    public static TerminalFontSource Primary => TerminalFontSource.FromStreamFactory(OpenBaseFont);

    /// <summary>Gets the default lazy fallback packs bundled with this package.</summary>
    public static IReadOnlyList<TerminalFontPack> FallbackPacks { get; } = new[]
    {
        new TerminalFontPack(
            "symbols-nerd-font-mono",
            new[] { TerminalFontSource.FromStreamFactory(OpenSymbolsFont) },
            isPrimary: false,
            ranges: new[]
            {
                new TerminalUnicodeRange(0xE000, 0xF8FF),   // BMP Private Use Area (Nerd Fonts / Powerline / PUA)
                new TerminalUnicodeRange(0xF0000, 0xFFFFD), // Supplementary PUA-A (rare; range hint)
            }),
    };

    /// <summary>Creates the default font configuration (primary + optional fallbacks, OS fallback disabled by default).</summary>
    public static TerminalFontConfiguration CreateDefaultConfiguration(bool useOsFallback = false)
    {
        return new TerminalFontConfiguration(
            Primary,
            FallbackPacks,
            new TerminalFontFallbackOptions { UseOsFallback = useOsFallback });
    }

    private static Stream OpenBaseFont() => OpenResource(BaseResource);
    private static Stream OpenSymbolsFont() => OpenResource(SymbolsResource);

    private static Stream OpenResource(string name)
    {
        var asm = typeof(UniversalTerminalFonts).GetTypeInfo().Assembly;
        var stream = asm.GetManifestResourceStream(name);
        if (stream is null)
        {
            throw new InvalidOperationException($"Embedded font resource not found: {name}");
        }

        return stream;
    }
}
