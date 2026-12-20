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

    /// <summary>Gets the default primary font source (DejaVu Sans Mono).</summary>
    public static TerminalFontSource Primary => TerminalFontSource.FromStreamFactory(OpenBaseFont);

    /// <summary>Gets the default fallback packs (currently none bundled beyond primary).</summary>
    public static IReadOnlyList<TerminalFontPack> FallbackPacks => Array.Empty<TerminalFontPack>();

    /// <summary>Creates the default font configuration (primary + optional fallbacks, OS fallback disabled by default).</summary>
    public static TerminalFontConfiguration CreateDefaultConfiguration(bool useOsFallback = false)
    {
        return new TerminalFontConfiguration(
            Primary,
            FallbackPacks,
            new TerminalFontFallbackOptions { UseOsFallback = useOsFallback });
    }

    private static Stream OpenBaseFont()
    {
        var asm = typeof(UniversalTerminalFonts).GetTypeInfo().Assembly;
        var stream = asm.GetManifestResourceStream(BaseResource);
        if (stream is null)
        {
            throw new InvalidOperationException($"Embedded font resource not found: {BaseResource}");
        }

        return stream;
    }
}
