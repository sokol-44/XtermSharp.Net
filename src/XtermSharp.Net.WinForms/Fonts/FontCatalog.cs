#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Fonts;

namespace XtermSharp.Net.WinForms.Fonts;

/// <summary>
/// WinForms-side font selection helper. Maps legacy bundled family names to the
/// default universal font pack and resolves custom family names through system
/// fonts; actual rendering and fallback live in <c>XtermSharp.Net.Skia</c>.
/// </summary>
internal static class FontCatalog
{
    private static readonly HashSet<string> LegacyBundledNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inconsolata",
        "JetBrains Mono",
        "Source Code Pro",
        "Fixedsys Excelsior",
    };

    /// <summary>
    /// Resolves a font family name to a renderer configuration.
    /// Empty/legacy names map to the default universal font; other names attempt
    /// system-font resolution.
    /// </summary>
    public static (TerminalFontConfiguration Configuration, string SourceDescription) ResolveConfiguration(string? family, bool useOsFallback)
    {
        if (string.IsNullOrWhiteSpace(family) || LegacyBundledNames.Contains(family))
        {
            var name = string.IsNullOrWhiteSpace(family) ? "Inconsolata" : family;
            return (UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback),
                $"bundled:universal(DejaVuSansMono),requested={name}");
        }

        var source = TryCreateSystemFontSource(family);
        if (source is not null)
        {
            return (new TerminalFontConfiguration(source, UniversalTerminalFonts.FallbackPacks,
                new TerminalFontFallbackOptions { UseOsFallback = useOsFallback }),
                $"system:{family}");
        }

        return (UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: true),
            "system:default");
    }

    private static TerminalFontSource? TryCreateSystemFontSource(string family)
    {
        try
        {
            using var typeface = SKTypeface.FromFamilyName(family);
            if (typeface is null)
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(typeface.FamilyName) || typeface.GlyphCount <= 0)
            {
                return null;
            }

            if (!typeface.FamilyName.Contains(family, StringComparison.OrdinalIgnoreCase) &&
                !family.Contains(typeface.FamilyName, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            using var skStream = typeface.OpenStream();
            if (skStream is null)
            {
                return null;
            }

            var length = checked((int)skStream.Length);
            if (length <= 0)
            {
                return null;
            }

            var bytes = new byte[length];
            var read = skStream.Read(bytes, length);
            if (read <= 0)
            {
                return null;
            }

            if (read != length)
            {
                Array.Resize(ref bytes, read);
            }

            return TerminalFontSource.FromBytes(bytes);
        }
        catch
        {
            return null;
        }
    }
}
