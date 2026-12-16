using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Deterministic glyph fixtures (work item 1215). No rig/host banner strings.
/// </summary>
internal sealed record GlyphFixture(
    string Id,
    string Class,
    string Text,
    bool ExpectInkInFirstCell,
    bool ExpectNoInkInFirstCell,
    string Notes = "");

internal static class GlyphFixtures
{
    public static string? FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            dir = dir.Parent;
        return dir?.FullName;
    }

    /// <summary>
    /// Loads v3 section fixtures from top-repo generated artifacts when present (skip-safe).
    /// Source generator: tools/glyph-harness/extract-lorem-v3-sections.mjs
    /// </summary>
    public static IReadOnlyList<GlyphFixture> TryLoadV3SectionFixtures()
    {
        var root = FindRepoRoot();
        if (root is null) return [];
        var manifestPath = Path.GetFullPath(Path.Combine(root, "..", "tools", ".analysis", "glyph-harness", "lorem-v3-sections", "manifest.json"));
        if (!File.Exists(manifestPath)) return [];

        using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
        if (!doc.RootElement.TryGetProperty("sections", out var sections) || sections.ValueKind != JsonValueKind.Array) return [];

        var list = new List<GlyphFixture>();
        var baseDir = Path.GetDirectoryName(manifestPath)!;
        foreach (var s in sections.EnumerateArray())
        {
            var id = s.TryGetProperty("id", out var idEl) ? idEl.GetString() ?? "" : "";
            var file = s.TryGetProperty("file", out var fileEl) ? fileEl.GetString() ?? "" : "";
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(file)) continue;
            if (id.StartsWith("__", StringComparison.Ordinal)) continue; // preamble/internal
            var path = Path.Combine(baseDir, file);
            if (!File.Exists(path)) continue;
            var text = File.ReadAllText(path);
            // Use first non-empty line as a renderable sample (sections may include header + payload).
            var sample = FirstRenderableLine(text);
            if (string.IsNullOrEmpty(sample)) continue;
            list.Add(new GlyphFixture(
                Id: "v3sec-" + Slug(id),
                Class: "v3-section",
                Text: sample + "\n",
                ExpectInkInFirstCell: true,
                ExpectNoInkInFirstCell: false,
                Notes: $"from v3 section {id}"));
        }
        return list;
    }

    private static string FirstRenderableLine(string text)
    {
        using var sr = new StringReader(text);
        string? line;
        while ((line = sr.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            if (line.StartsWith("[", StringComparison.Ordinal) && line.Contains(']')) continue; // section header
            return line;
        }
        return "";
    }

    private static string Slug(string s)
    {
        var chars = s.ToLowerInvariant().ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            if (!char.IsLetterOrDigit(chars[i])) chars[i] = '-';
        var slug = new string(chars).Trim('-');
        while (slug.Contains("--", StringComparison.Ordinal)) slug = slug.Replace("--", "-", StringComparison.Ordinal);
        return slug.Length > 50 ? slug[..50] : slug;
    }
    // 6A: minimal per-class fixtures (deterministic).
    public static IReadOnlyList<GlyphFixture> MinimalPerClass() =>
    [
        new("ascii-A", "ascii", "A\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false),
        new("space", "whitespace", " \n", ExpectInkInFirstCell: false, ExpectNoInkInFirstCell: true),
        new("box-corner", "box-drawing", "┌\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false, Notes: "FSEX301 has box drawing"),
        new("block-full", "block", "█\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false),
        new("braille", "braille", "⠋\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false, Notes: "FSEX301 includes braille glyph (verified)"),
        new("combining-e-acute", "combining", "e\u0301\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false, Notes: "base+combining; cell 0 should have ink"),
    ];

    // 6B: v3-derived deterministic slices (small, no rig banner). Source: lorem_ipsum_test-v3.sh payload.
    public static IReadOnlyList<GlyphFixture> V3Slices() =>
    [
        new("v3-ascii-slice", "ascii", "THE QUICK BROWN FOX JUMPS OVER THE LAZY DOG 0123456789\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false, Notes: "from [LATIN / ASCII]"),
        new("v3-box-slice", "box-drawing", "┌──────────┬──────────┐\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false, Notes: "from [BOX DRAWING]"),
        new("v3-block-slice", "block", "█▀▄▌▐░▒▓ ■□▪▫ ●○◆◇ ▲△\n", ExpectInkInFirstCell: true, ExpectNoInkInFirstCell: false, Notes: "from [BLOCK & GEOMETRIC]"),
    ];
}
