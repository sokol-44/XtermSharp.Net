namespace XtermSharp.Net.Skia.Fonts;

/// <summary>
/// Controls fallback behavior for glyph resolution.
/// </summary>
public sealed class TerminalFontFallbackOptions
{
    /// <summary>
    /// When true, the resolver may ask the OS/Skia font manager for a matching glyph as a last resort.
    /// Default is false for deterministic behavior; hosts may enable in production.
    /// </summary>
    public bool UseOsFallback { get; init; }

    /// <summary>Maximum font payload size accepted from a source (bytes). Default 64 MiB.</summary>
    public int MaxFontBytes { get; init; } = 64 * 1024 * 1024;
}
