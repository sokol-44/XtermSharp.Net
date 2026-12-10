#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using Avalonia.Platform;
using SkiaSharp;

namespace XtermSharp.Net.Avalonia.Fonts;

/// <summary>
/// Registry of bundled typefaces. <see cref="Controls.TerminalControl"/> resolves
/// the selected family through this catalog and keeps its own system fallback
/// chain when a registered stream cannot be parsed.
/// </summary>
/// <remarks>
/// The package ships four faces as Avalonia resources (<c>Assets/*.ttf</c>, see
/// <c>Assets/Licenses</c>); <see cref="RegisterBundledFonts"/> wires them without
/// any host setup. A host may register additional faces, or replace a bundled one.
/// </remarks>
public static class FontCatalog
{
    /// <summary>
    /// Bundled faces: family name and the file name under <c>avares://XtermSharp.Net.Avalonia/Assets/</c>.
    /// </summary>
    private static readonly (string Family, string FileName)[] BundledAssets =
    [
        ("Inconsolata", "Inconsolata.ttf"),
        ("JetBrains Mono", "JetBrainsMono-Regular.ttf"),
        ("Source Code Pro", "SourceCodePro-Regular.ttf"),
        ("Fixedsys Excelsior", "FSEX301.ttf"),
    ];

    private static readonly ConcurrentDictionary<string, Func<Stream>> Factories = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, Lazy<SKTypeface?>> Typefaces = new(StringComparer.OrdinalIgnoreCase);
    private static int _bundledRegistered;

    /// <summary>
    /// Families offered in the UI (order matches the combo box). Every selectable
    /// face is bundled — there is no selectable "system default" entry; legacy or
    /// custom chains fall back to <c>Inconsolata</c>.
    /// </summary>
    public static IReadOnlyList<string> BundledFamilies { get; } =
        ["Inconsolata", "JetBrains Mono", "Source Code Pro", "Fixedsys Excelsior"];

    /// <summary>
    /// Registers every bundled face exactly once (idempotent, thread-safe). Called
    /// by the <see cref="Controls.TerminalControl"/> constructor, so a host that
    /// only drops the control in a window needs no font setup at all.
    /// </summary>
    public static void RegisterBundledFonts()
    {
        if (Interlocked.Exchange(ref _bundledRegistered, 1) == 1)
        {
            return;
        }

        var assemblyName = typeof(FontCatalog).Assembly.GetName().Name;
        foreach (var (family, fileName) in BundledAssets)
        {
            var uri = new Uri($"avares://{assemblyName}/Assets/{fileName}");
            Register(family, () => AssetLoader.Open(uri));
        }
    }

    /// <summary>
    /// Registers a font family backed by a fresh stream on each resolve attempt.
    /// Re-registering a family clears its cached typeface.
    /// </summary>
    /// <param name="family">Family name (case-insensitive).</param>
    /// <param name="streamFactory">Creates a new font stream; SkiaSharp takes ownership of each stream.</param>
    public static void Register(string family, Func<Stream> streamFactory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(family);
        ArgumentNullException.ThrowIfNull(streamFactory);

        Factories[family] = streamFactory;
        Typefaces.TryRemove(family, out _);
    }

    /// <summary>
    /// Resolves a registered family to a cached typeface, or null when unknown or
    /// the stream cannot be parsed. The cache uses <see cref="Lazy{T}"/> so
    /// concurrent renders load each face once.
    /// </summary>
    /// <param name="family">Family name; null/whitespace returns null.</param>
    /// <returns>Cached typeface, or null to let the caller use its fallback chain.</returns>
    public static SKTypeface? Resolve(string? family)
    {
        if (string.IsNullOrWhiteSpace(family)
            || !Factories.TryGetValue(family, out var factory))
        {
            return null;
        }

        var lazy = Typefaces.GetOrAdd(family, name =>
            new Lazy<SKTypeface?>(() =>
            {
                try
                {
                    // SKTypeface.FromStream takes ownership of the stream.
                    using var stream = factory();
                    return SKTypeface.FromStream(stream);
                }
                catch (Exception ex) when (ex is IOException or ArgumentException or InvalidOperationException)
                {
                    // A malformed/missing resource must not break the terminal;
                    // the caller's system fallback chain takes over.
                    return null;
                }
            }, LazyThreadSafetyMode.ExecutionAndPublication));
        return lazy.Value;
    }

    /// <summary>
    /// Clears registrations and cached typefaces, including the bundled set so the
    /// next <see cref="RegisterBundledFonts"/> call re-registers it. Used by tests
    /// to isolate cases; production code calls this only during startup.
    /// </summary>
    public static void Clear()
    {
        Factories.Clear();
        Typefaces.Clear();
        Volatile.Write(ref _bundledRegistered, 0);
    }
}
