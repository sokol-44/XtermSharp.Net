#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using SkiaSharp;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Fonts;

namespace XtermSharp.Net.Avalonia.Fonts;

/// <summary>
/// Avalonia-side font selection compat shim. Maps legacy family names to the default
/// universal font pack and allows custom family names to resolve via system fonts.
/// The actual rendering/fallback is owned by <c>XtermSharp.Net.Skia</c>.
/// </summary>
public static class FontCatalog
{
    private static readonly HashSet<string> LegacyBundledNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Inconsolata",
        "JetBrains Mono",
        "Source Code Pro",
        "Fixedsys Excelsior",
    };

    /// <summary>Families offered in the UI (legacy names kept for compatibility).</summary>
    public static IReadOnlyList<string> BundledFamilies { get; } =
        ["Inconsolata", "JetBrains Mono", "Source Code Pro", "Fixedsys Excelsior"];

    /// <summary>No-op kept for backward compatibility. Default fonts are provided by <see cref="UniversalTerminalFonts"/>.</summary>
    public static void RegisterBundledFonts()
    {
        // Default embedded fonts are provided by XtermSharp.Net.Fonts.Universal.
    }

    /// <summary>
    /// Legacy API kept for binary/source compatibility. Registration is ignored;
    /// default fonts are provided by <see cref="UniversalTerminalFonts"/>.
    /// </summary>
    public static void Register(string family, Func<Stream> streamFactory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        ArgumentNullException.ThrowIfNull(streamFactory);
        // Intentionally no-op: renderer uses TerminalFontSource-based configuration.
    }

    /// <summary>
    /// Legacy API kept for binary/source compatibility. Returns null; use
    /// <see cref="ResolveConfiguration"/> for renderer font configuration.
    /// </summary>
    public static SKTypeface? Resolve(string? family) => null;

    /// <summary>
    /// Resolves a font family name to a renderer configuration.
    /// Empty/legacy names map to the default universal font. Other names attempt system-font resolution.
    /// </summary>
    public static (TerminalFontConfiguration Configuration, string SourceDescription) ResolveConfiguration(string? family, bool useOsFallback)
    {
        if (string.IsNullOrWhiteSpace(family) || LegacyBundledNames.Contains(family))
        {
            var name = string.IsNullOrWhiteSpace(family) ? "Inconsolata" : family;
            return (UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback),
                $"bundled:universal(DejaVuSansMono),requested={name}");
        }

        // Custom family name: try system font as primary (Avalonia/host-side resolution; bytes passed to renderer).
        var source = TryCreateSystemFontSource(family);
        if (source is not null)
        {
            return (new TerminalFontConfiguration(source, UniversalTerminalFonts.FallbackPacks,
                new TerminalFontFallbackOptions { UseOsFallback = useOsFallback }),
                $"system:{family}");
        }

        // Unknown custom family: default universal + OS fallback tail.
        return (UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: true),
            "system:default");
    }

    /// <summary>Clears no-op cache state (kept for backward compat/tests).</summary>
    public static void Clear()
    {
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

            // Reject obvious fallback mismatch when Skia returns a different family.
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
