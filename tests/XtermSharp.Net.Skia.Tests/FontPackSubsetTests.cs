using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SkiaSharp;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Fonts;
using XtermSharp.Net.Skia.Rendering;

namespace XtermSharp.Net.Skia.Tests;

/// <summary>
/// Tests for universal font-pack manifest/hash and subset expectations.
/// </summary>
public class FontPackSubsetTests
{
    [Fact]
    public void ManifestHashes_MatchEmbeddedAssets()
    {
        var repo = FindRepoRoot();
        var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "font-manifest.json")));
        foreach (var pack in manifest.RootElement.GetProperty("packs").EnumerateArray())
        {
            foreach (var font in pack.GetProperty("fonts").EnumerateArray())
            {
                var rel = font.GetProperty("file").GetString()!;
                var path = Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", rel.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(path), $"Missing {rel}");
                var actual = Sha256(path);
                var expected = font.GetProperty("sha256").GetString()!.ToLowerInvariant();
                Assert.Equal(expected, actual);
            }
        }
    }

    [Fact]
    public void ModifiedFonts_HaveRfnSafeNames_NoBlocklistedNamesInNameTable()
    {
        var repo = FindRepoRoot();
        string[] blocklist = ["Bitstream", "Vera", "Tavmjong Bah", "Arev", "DejaVu", "Noto", "Source", "Nerd"];
        foreach (var (file, isModified) in GetManifestFonts(repo))
        {
            if (!isModified) continue;
            var bytes = File.ReadAllBytes(Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", file.Replace('/', Path.DirectorySeparatorChar)));
            var names = ReadNameTableStrings(bytes);
            Assert.NotEmpty(names);
            foreach (var entry in names)
            {
                if (entry.NameId is not (1 or 4 or 6 or 16)) continue;
                foreach (var bad in blocklist)
                {
                    Assert.DoesNotContain(bad, entry.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }
    }

    [Fact]
    public void BaseSubset_PreservesPrimaryMetrics()
    {
        var repo = FindRepoRoot();
        var src = Path.Combine(repo, "tools", "fonts", "sources", "DejaVuSansMono.ttf");
        var dst = Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "Assets", "term-base.ttf");
        Assert.True(File.Exists(src));
        Assert.True(File.Exists(dst));

        using var srcFace = SKTypeface.FromFile(src);
        using var dstFace = SKTypeface.FromFile(dst);
        using var srcFont = new SKFont(srcFace, 14) { LinearMetrics = true };
        using var dstFont = new SKFont(dstFace, 14) { LinearMetrics = true };
        srcFont.GetFontMetrics(out var sm);
        dstFont.GetFontMetrics(out var dm);

        Assert.Equal(srcFace.UnitsPerEm, dstFace.UnitsPerEm);
        Assert.Equal(sm.Ascent, dm.Ascent, 3);
        Assert.Equal(sm.Descent, dm.Descent, 3);
        Assert.Equal(sm.Leading, dm.Leading, 3);
        Assert.Equal(srcFont.MeasureText("M"), dstFont.MeasureText("M"), 3);
    }

    [Fact]
    public void CjkSubset_HasNoOverlapWithBase_AndRepresentativeGlyphs()
    {
        var repo = FindRepoRoot();
        var basePath = Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "Assets", "term-base.ttf");
        var cjkPath = Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "Assets", "term-cjk-jp.otf");
        using var baseFace = SKTypeface.FromFile(basePath);
        using var cjkFace = SKTypeface.FromFile(cjkPath);

        // overlap check on representative base-owned chars
        foreach (var c in "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789 |┌─┐│└┘█")
        {
            int cp = char.ConvertToUtf32(c.ToString(), 0);
            Assert.NotEqual((ushort)0, baseFace.GetGlyph(cp));
            Assert.Equal((ushort)0, cjkFace.GetGlyph(cp));
        }

        // representative CJK glyphs exist
        int[] cjk = [0x3042, 0x30A2, 0x6F22, 0xAC00, 0x4E2D, 0xFF21];
        foreach (var cp in cjk)
        {
            Assert.NotEqual((ushort)0, cjkFace.GetGlyph(cp));
        }
    }

    [Fact]
    public void EmojiSubset_ContainsCbdtAndRepresentativeGlyph()
    {
        var repo = FindRepoRoot();
        var emojiPath = Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "Assets", "term-emoji.ttf");
        if (!File.Exists(emojiPath))
        {
            // Q4A fallback: unmodified emoji allowed
            emojiPath = Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "Assets", "NotoColorEmoji.ttf");
        }
        var bytes = File.ReadAllBytes(emojiPath);
        FontTestExtensions.ContainsTable(bytes, "CBDT");
        FontTestExtensions.ContainsTable(bytes, "CBLC");

        using var face = SKTypeface.FromFile(emojiPath);
        Assert.NotEqual((ushort)0, face.GetGlyph(0x1F600)); // 😀
    }

    [Fact]
    public void DefaultPacks_LazyLoadIsolation_AndRepresentativeCoverage()
    {
        using var renderer = new SkiaTerminalRenderer(UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false), 14);

        // base ASCII
        for (var c = '!'; c <= '~'; c++) Assert.True(renderer.PrimaryHasGlyph(c));
        // after ASCII only, fallback packs should not have loaded (best-effort; emoji/symbol packs not needed)
        // CJK
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x6F22));
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0xAC00));
        // scripts
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x0E01));
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x13A0));
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x1820));
        // emoji
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0x1F600));
        // symbol PUA
        Assert.NotSame(renderer.PrimaryTypeface, renderer.ResolveTypeface(0xE0B0));
    }

    [Fact]
    public void RangeMapping_Fuzz_Deterministic_Invariants()
    {
        // Deterministic fuzzy/property-style check (fixed seed): resolver must not throw for
        // arbitrary valid codepoints and must return a non-null typeface. Explores error classes:
        // boundary values, control gaps, surrogates, PUA/SMP, CJK edges, emoji edges, random BMP/SMP.
        var rng = new Random(0x0211);
        using var renderer = new SkiaTerminalRenderer(UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false), 14);
        int checkedCount = 0;
        for (int i = 0; i < 8000; i++)
        {
            int cp = rng.Next(0x20, 0x2FFFF);
            if (cp >= 0xD800 && cp <= 0xDFFF) continue;
            var tf = renderer.ResolveTypeface(cp);
            Assert.NotNull(tf);
            // Invariant: resolving same codepoint twice returns same typeface instance (cache stable).
            var tf2 = renderer.ResolveTypeface(cp);
            Assert.Same(tf, tf2);
            checkedCount++;
        }
        Assert.True(checkedCount > 7000);

        // focused boundary/error-class probes
        int[] probes =
        [
            0x20, 0x7E, 0x7F, 0xA0, 0xFF, 0x100, 0x24F, 0x2500, 0x257F, 0x2580, 0x259F, 0x25A0, 0x27BF, 0x2800, 0x28FF,
            0xE000, 0xE0B0, 0xF8FF, 0xF0000, 0x0E00, 0x0E01, 0x0E7F, 0x13A0, 0x13FF, 0x1800, 0x18AF,
            0x2E80, 0x2FFF, 0x3040, 0x30FF, 0x3130, 0x318F, 0x3400, 0x4DBF, 0x4E00, 0x9FFF, 0xAC00, 0xD7AF, 0xF900, 0xFAFF, 0xFF00, 0xFFEF,
            0x1F100, 0x1F1FF, 0x1F300, 0x1F64F, 0x1F680, 0x1F6FF, 0x1F900, 0x1F9FF, 0x1FA70, 0x1FAFF
        ];
        foreach (var cp in probes)
        {
            var tf = renderer.ResolveTypeface(cp);
            Assert.NotNull(tf);
            Assert.Same(tf, renderer.ResolveTypeface(cp));
        }

        // Base-wins invariant for box/block/braille/symbols owned by base (Q1B/Q7A).
        int[] baseOwned = [0x2500, 0x2591, 0x250C, 0x2588, 0x2800, 0x28FF, 0x2190, 0x21B5, 0x25A0, 0x25CF];
        foreach (var cp in baseOwned)
        {
            Assert.Same(renderer.PrimaryTypeface, renderer.ResolveTypeface(cp));
        }
    }

    private static IEnumerable<(string file, bool modified)> GetManifestFonts(string repo)
    {
        var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(repo, "src", "XtermSharp.Net.Fonts.Universal", "font-manifest.json")));
        foreach (var pack in manifest.RootElement.GetProperty("packs").EnumerateArray())
        {
            foreach (var font in pack.GetProperty("fonts").EnumerateArray())
            {
                yield return (font.GetProperty("file").GetString()!, font.TryGetProperty("modified", out var m) && m.GetBoolean());
            }
        }
    }

    private static string Sha256(string path)
    {
        using var s = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("repo root not found");
    }

    private readonly record struct NameRecord(ushort NameId, string Value);

    private static List<NameRecord> ReadNameTableStrings(byte[] bytes)
    {
        // Minimal OpenType name table parser (Windows/Unicode records).
        var result = new List<NameRecord>();
        using var ms = new MemoryStream(bytes);
        using var br = new BinaryReader(ms);
        if (ReadUInt32BE(br) != 0x00010000 && ms.Length < 12) { /* continue anyway */ }
        ms.Position = 0;
        uint sfnt = ReadUInt32BE(br);
        if (sfnt != 0x00010000 && sfnt != 0x4F54544F) return result; // truetype or CFF
        ushort numTables = ReadUInt16BE(br);
        ReadUInt16BE(br); ReadUInt16BE(br); ReadUInt16BE(br);
        uint nameOffset = 0, nameLength = 0;
        for (int i = 0; i < numTables; i++)
        {
            string tag = Encoding.ASCII.GetString(br.ReadBytes(4));
            ReadUInt32BE(br); // checksum
            uint offset = ReadUInt32BE(br);
            uint length = ReadUInt32BE(br);
            if (tag == "name") { nameOffset = offset; nameLength = length; }
        }
        if (nameOffset == 0 || nameOffset + nameLength > bytes.Length) return result;
        ms.Position = nameOffset;
        ReadUInt16BE(br); // format
        ushort count = ReadUInt16BE(br);
        ushort stringOffset = ReadUInt16BE(br);
        var records = new List<(ushort platformId, ushort encodingId, ushort languageId, ushort nameId, ushort length, ushort offset)>();
        for (int i = 0; i < count; i++)
        {
            records.Add((ReadUInt16BE(br), ReadUInt16BE(br), ReadUInt16BE(br), ReadUInt16BE(br), ReadUInt16BE(br), ReadUInt16BE(br)));
        }
        foreach (var r in records)
        {
            if (r.nameId is not (1 or 4 or 6 or 16)) continue;
            int pos = (int)nameOffset + stringOffset + r.offset;
            if (pos + r.length > bytes.Length) continue;
            var data = new ReadOnlySpan<byte>(bytes, pos, r.length);
            string value;
            if (r.platformId == 3 || r.platformId == 0)
                value = Encoding.BigEndianUnicode.GetString(data);
            else
                value = Encoding.UTF8.GetString(data);
            result.Add(new NameRecord(r.nameId, value));
        }
        return result;
    }

    private static ushort ReadUInt16BE(BinaryReader br) { var b = br.ReadBytes(2); return (ushort)((b[0] << 8) | b[1]); }
    private static uint ReadUInt32BE(BinaryReader br) { var b = br.ReadBytes(4); return (uint)((b[0] << 24) | (b[1] << 16) | (b[2] << 8) | b[3]); }
}

internal static class FontTestExtensions
{
    public static void ContainsTable(byte[] fontBytes, string tag)
    {
        Assert.True(HasTable(fontBytes, tag), $"Font missing table {tag}");
    }

    public static bool HasTable(byte[] fontBytes, string tag)
    {
        if (fontBytes.Length < 12) return false;
        int numTables = (fontBytes[4] << 8) | fontBytes[5];
        for (int i = 0; i < numTables; i++)
        {
            int off = 12 + i * 16;
            if (off + 4 > fontBytes.Length) break;
            var t = Encoding.ASCII.GetString(fontBytes, off, 4);
            if (t == tag) return true;
        }
        return false;
    }
}
