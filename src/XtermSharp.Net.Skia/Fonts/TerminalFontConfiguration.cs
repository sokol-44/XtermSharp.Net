using System;
using System.Collections.Generic;

namespace XtermSharp.Net.Skia.Fonts;

/// <summary>
/// Font configuration for the Skia terminal renderer.
/// Primary defines cell metrics; fallback packs are used for missing glyphs.
/// </summary>
public sealed class TerminalFontConfiguration
{
    /// <summary>Creates a font configuration.</summary>
    /// <param name="primary">Primary font source (defines cell metrics). Must not be null.</param>
    /// <param name="fallbackPacks">Optional fallback packs in priority order.</param>
    /// <param name="options">Fallback/validation options.</param>
    public TerminalFontConfiguration(
        TerminalFontSource primary,
        IReadOnlyList<TerminalFontPack>? fallbackPacks = null,
        TerminalFontFallbackOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(primary);
        Primary = primary;
        FallbackPacks = fallbackPacks ?? Array.Empty<TerminalFontPack>();
        Options = options ?? new TerminalFontFallbackOptions();
    }

    /// <summary>Primary font source (defines cell metrics).</summary>
    public TerminalFontSource Primary { get; }

    /// <summary>Fallback packs in priority order.</summary>
    public IReadOnlyList<TerminalFontPack> FallbackPacks { get; }

    /// <summary>Fallback/validation options.</summary>
    public TerminalFontFallbackOptions Options { get; }
}
