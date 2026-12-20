using System;
using System.Collections.Generic;

namespace XtermSharp.Net.Skia.Fonts;

/// <summary>
/// A named font pack (one or more font sources) used by the terminal fallback resolver.
/// Packs are loaded lazily by the renderer when a codepoint needs them.
/// </summary>
public sealed class TerminalFontPack
{
    /// <summary>Creates a font pack.</summary>
    /// <param name="name">Stable pack name (for diagnostics/tests).</param>
    /// <param name="sources">Font sources in priority order.</param>
    /// <param name="isPrimary">When true, this pack defines primary cell metrics.</param>
    /// <param name="ranges">Unicode ranges this pack is intended to cover; empty means "try when asked" (used for primary/symbol fallback).</param>
    public TerminalFontPack(string name, IReadOnlyList<TerminalFontSource> sources, bool isPrimary = false, IReadOnlyList<TerminalUnicodeRange>? ranges = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Font pack name must not be empty.", nameof(name));
        }

        ArgumentNullException.ThrowIfNull(sources);
        if (sources.Count == 0)
        {
            throw new ArgumentException("Font pack must contain at least one source.", nameof(sources));
        }

        Name = name;
        Sources = sources;
        IsPrimary = isPrimary;
        Ranges = ranges ?? Array.Empty<TerminalUnicodeRange>();
    }

    /// <summary>Stable pack name.</summary>
    public string Name { get; }

    /// <summary>Font sources in priority order.</summary>
    public IReadOnlyList<TerminalFontSource> Sources { get; }

    /// <summary>True when this pack defines primary cell metrics.</summary>
    public bool IsPrimary { get; }

    /// <summary>Declared Unicode ranges covered by this pack (hint for lazy loading).</summary>
    public IReadOnlyList<TerminalUnicodeRange> Ranges { get; }
}

/// <summary>Inclusive Unicode codepoint range used for lazy pack selection.</summary>
public readonly struct TerminalUnicodeRange : IEquatable<TerminalUnicodeRange>
{
    /// <summary>Creates a range.</summary>
    /// <param name="start">First codepoint (inclusive).</param>
    /// <param name="end">Last codepoint (inclusive).</param>
    public TerminalUnicodeRange(int start, int end)
    {
        Start = start;
        End = end;
    }

    /// <summary>First codepoint (inclusive).</summary>
    public int Start { get; }

    /// <summary>Last codepoint (inclusive).</summary>
    public int End { get; }

    /// <summary>Returns true when <paramref name="codePoint"/> is inside this range.</summary>
    public bool Contains(int codePoint) => codePoint >= Start && codePoint <= End;

    /// <inheritdoc />
    public bool Equals(TerminalUnicodeRange other) => Start == other.Start && End == other.End;

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is TerminalUnicodeRange other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Start, End);

    /// <summary>Equality operator.</summary>
    public static bool operator ==(TerminalUnicodeRange left, TerminalUnicodeRange right) => left.Equals(right);

    /// <summary>Inequality operator.</summary>
    public static bool operator !=(TerminalUnicodeRange left, TerminalUnicodeRange right) => !left.Equals(right);
}
