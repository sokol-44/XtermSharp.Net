using System;
using System.Collections.Generic;
using SkiaSharp;

namespace XtermSharp.Net.Skia.Fonts;

/// <summary>
/// Resolves codepoints to typefaces using a primary face and ordered fallback packs.
/// Owns all loaded <see cref="SKTypeface"/> instances it creates.
/// </summary>
internal sealed class TerminalGlyphResolver : IDisposable
{
    private readonly TerminalFontConfiguration _configuration;
    private readonly List<SKTypeface> _ownedTypefaces = new();
    private readonly Dictionary<int, SKTypeface?[]> _packTypefaceCache = new();
    private readonly Dictionary<int, SKTypeface?> _codepointCache = new();
    private bool _disposed;

    public TerminalGlyphResolver(TerminalFontConfiguration configuration)
    {
        _configuration = configuration ?? throw new ArgumentNullException(nameof(configuration));
        PrimaryTypeface = configuration.Primary.LoadTypeface(configuration.Options.MaxFontBytes);
        _ownedTypefaces.Add(PrimaryTypeface);
    }

    public SKTypeface PrimaryTypeface { get; }

    /// <summary>Number of fallback pack sources loaded (for lazy-load tests/diagnostics).</summary>
    public int LoadedFallbackSourceCount { get; private set; }

    /// <summary>Number of OS fallback lookups that returned a typeface.</summary>
    public int OsFallbackHitCount { get; private set; }

    public SKTypeface Resolve(int codePoint)
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(TerminalGlyphResolver));
        }

        if (codePoint <= 0x20 || codePoint == 0x7f)
        {
            return PrimaryTypeface;
        }

        if (_codepointCache.TryGetValue(codePoint, out var cached))
        {
            return cached ?? PrimaryTypeface;
        }

        // Primary first.
        if (HasGlyph(PrimaryTypeface, codePoint))
        {
            _codepointCache[codePoint] = PrimaryTypeface;
            return PrimaryTypeface;
        }

        // Fallback packs in order; prefer packs whose declared ranges match.
        for (var packIndex = 0; packIndex < _configuration.FallbackPacks.Count; packIndex++)
        {
            var pack = _configuration.FallbackPacks[packIndex];
            if (pack.Ranges.Count > 0 && !RangeMatches(pack.Ranges, codePoint))
            {
                continue;
            }

            var typefaces = GetOrLoadPackTypefaces(packIndex, pack);
            for (var i = 0; i < typefaces.Length; i++)
            {
                var tf = typefaces[i];
                if (tf is not null && HasGlyph(tf, codePoint))
                {
                    _codepointCache[codePoint] = tf;
                    return tf;
                }
            }
        }

        // Second pass: packs without range match (or ranges empty) that were skipped above? No - empty ranges were tried.
        // Try packs with ranges that did not match as a last bundled resort only when no range-matched pack resolved.
        for (var packIndex = 0; packIndex < _configuration.FallbackPacks.Count; packIndex++)
        {
            var pack = _configuration.FallbackPacks[packIndex];
            if (pack.Ranges.Count == 0 || RangeMatches(pack.Ranges, codePoint))
            {
                continue;
            }

            var typefaces = GetOrLoadPackTypefaces(packIndex, pack);
            for (var i = 0; i < typefaces.Length; i++)
            {
                var tf = typefaces[i];
                if (tf is not null && HasGlyph(tf, codePoint))
                {
                    _codepointCache[codePoint] = tf;
                    return tf;
                }
            }
        }

        if (_configuration.Options.UseOsFallback)
        {
            var os = SKFontManager.Default.MatchCharacter(codePoint);
            if (os is not null)
            {
                if (HasGlyph(os, codePoint))
                {
                    OsFallbackHitCount++;
                    _ownedTypefaces.Add(os);
                    _codepointCache[codePoint] = os;
                    return os;
                }

                os.Dispose();
            }
        }

        _codepointCache[codePoint] = null;
        return PrimaryTypeface;
    }

    private SKTypeface?[] GetOrLoadPackTypefaces(int packIndex, TerminalFontPack pack)
    {
        if (_packTypefaceCache.TryGetValue(packIndex, out var cached))
        {
            return cached;
        }

        var arr = new SKTypeface?[pack.Sources.Count];
        for (var i = 0; i < pack.Sources.Count; i++)
        {
            try
            {
                var tf = pack.Sources[i].LoadTypeface(_configuration.Options.MaxFontBytes);
                _ownedTypefaces.Add(tf);
                arr[i] = tf;
                LoadedFallbackSourceCount++;
            }
            catch
            {
                // Bad source must not break terminal rendering; skip it.
                arr[i] = null;
            }
        }

        _packTypefaceCache[packIndex] = arr;
        return arr;
    }

    private static bool RangeMatches(IReadOnlyList<TerminalUnicodeRange> ranges, int codePoint)
    {
        for (var i = 0; i < ranges.Count; i++)
        {
            if (ranges[i].Contains(codePoint))
            {
                return true;
            }
        }

        return false;
    }

    internal static bool HasGlyph(SKTypeface typeface, int codePoint)
    {
        // SKTypeface.GetGlyph returns 0 for missing glyph.
        return typeface.GetGlyph(codePoint) != 0;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        for (var i = 0; i < _ownedTypefaces.Count; i++)
        {
            _ownedTypefaces[i].Dispose();
        }

        _ownedTypefaces.Clear();
        _packTypefaceCache.Clear();
        _codepointCache.Clear();
    }
}
