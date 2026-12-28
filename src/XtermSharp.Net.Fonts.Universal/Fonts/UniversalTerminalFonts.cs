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
    /// <summary>
    /// 0.2.11: base/cjk/emoji are RFN-safe subset outputs (see tools/fonts/build-font-packs.py + font-manifest.json).
    /// </summary>
    private const string BaseResource = "XtermSharp.Net.Fonts.Universal.Assets.term-base.ttf";
    private const string SymbolsResource = "XtermSharp.Net.Fonts.Universal.Assets.SymbolsNerdFontMono-Regular.ttf";
    private const string ThaiResource = "XtermSharp.Net.Fonts.Universal.Assets.NotoSansThai-Regular.ttf";
    private const string CherokeeResource = "XtermSharp.Net.Fonts.Universal.Assets.NotoSansCherokee-Regular.ttf";
    private const string MongolianResource = "XtermSharp.Net.Fonts.Universal.Assets.NotoSansMongolian-Regular.ttf";
    private const string CjkJpResource = "XtermSharp.Net.Fonts.Universal.Assets.term-cjk-jp.otf";
    private const string EmojiResource = "XtermSharp.Net.Fonts.Universal.Assets.term-emoji.ttf";
    private const string EmojiFallbackResource = "XtermSharp.Net.Fonts.Universal.Assets.NotoColorEmoji.ttf";

    /// <summary>Gets the default primary font source (subsetted DejaVu Sans Mono, RFN-safe).</summary>
    public static TerminalFontSource Primary => TerminalFontSource.FromStreamFactory(OpenBaseFont);

    /// <summary>Gets the default lazy fallback packs bundled with this package.</summary>
    public static IReadOnlyList<TerminalFontPack> FallbackPacks { get; } = new[]
    {
        new TerminalFontPack(
            "symbols-nerd-font-mono",
            new[] { TerminalFontSource.FromStreamFactory(() => OpenResource(SymbolsResource)) },
            isPrimary: false,
            ranges: new[]
            {
                new TerminalUnicodeRange(0xE000, 0xF8FF),   // BMP Private Use Area (Nerd Fonts / Powerline / PUA)
                new TerminalUnicodeRange(0xF0000, 0xFFFFD), // Supplementary PUA-A (range hint)
            }),
        new TerminalFontPack(
            "scripts-noto",
            new[]
            {
                TerminalFontSource.FromStreamFactory(() => OpenResource(ThaiResource)),
                TerminalFontSource.FromStreamFactory(() => OpenResource(CherokeeResource)),
                TerminalFontSource.FromStreamFactory(() => OpenResource(MongolianResource)),
            },
            isPrimary: false,
            ranges: new[]
            {
                new TerminalUnicodeRange(0x0E00, 0x0E7F), // Thai
                new TerminalUnicodeRange(0x13A0, 0x13FF), // Cherokee
                new TerminalUnicodeRange(0xAB70, 0xABBF), // Cherokee Supplement
                new TerminalUnicodeRange(0x1800, 0x18AF), // Mongolian
            }),
        new TerminalFontPack(
            "cjk-noto-sans-mono-jp",
            new[] { TerminalFontSource.FromStreamFactory(() => OpenResource(CjkJpResource)) },
            isPrimary: false,
            ranges: new[]
            {
                new TerminalUnicodeRange(0x1100, 0x11FF), // Hangul Jamo
                new TerminalUnicodeRange(0x2E80, 0x2EFF), // CJK Radicals Supplement
                new TerminalUnicodeRange(0x2F00, 0x2FDF), // Kangxi Radicals
                new TerminalUnicodeRange(0x3000, 0x303F), // CJK Symbols and Punctuation
                new TerminalUnicodeRange(0x3040, 0x309F), // Hiragana
                new TerminalUnicodeRange(0x30A0, 0x30FF), // Katakana
                new TerminalUnicodeRange(0x3100, 0x312F), // Bopomofo
                new TerminalUnicodeRange(0x3130, 0x318F), // Hangul Compatibility Jamo
                new TerminalUnicodeRange(0x31F0, 0x31FF), // Katakana Phonetic Extensions
                new TerminalUnicodeRange(0x3200, 0x32FF), // Enclosed CJK Letters and Months
                new TerminalUnicodeRange(0x3300, 0x33FF), // CJK Compatibility
                new TerminalUnicodeRange(0x3400, 0x4DBF), // CJK Unified Ideographs Extension A
                new TerminalUnicodeRange(0x4E00, 0x9FFF), // CJK Unified Ideographs
                new TerminalUnicodeRange(0xAC00, 0xD7AF), // Hangul Syllables
                new TerminalUnicodeRange(0xF900, 0xFAFF), // CJK Compatibility Ideographs
                new TerminalUnicodeRange(0xFE30, 0xFE4F), // CJK Compatibility Forms
                new TerminalUnicodeRange(0xFF00, 0xFFEF), // Halfwidth and Fullwidth Forms
            }),
        new TerminalFontPack(
            "emoji-noto-color",
            new[] { TerminalFontSource.FromStreamFactory(OpenEmojiFont) },
            isPrimary: false,
            ranges: new[]
            {
                new TerminalUnicodeRange(0x2600, 0x26FF),   // Misc Symbols
                new TerminalUnicodeRange(0x2700, 0x27BF),   // Dingbats
                new TerminalUnicodeRange(0x1F100, 0x1F1FF), // Enclosed Alphanumeric Supplement / Regional Indicators
                new TerminalUnicodeRange(0x1F300, 0x1F5FF), // Misc Symbols and Pictographs
                new TerminalUnicodeRange(0x1F600, 0x1F64F), // Emoticons
                new TerminalUnicodeRange(0x1F680, 0x1F6FF), // Transport and Map Symbols
                new TerminalUnicodeRange(0x1F700, 0x1F77F), // Alchemical Symbols
                new TerminalUnicodeRange(0x1F900, 0x1F9FF), // Supplemental Symbols and Pictographs
                new TerminalUnicodeRange(0x1FA70, 0x1FAFF), // Symbols and Pictographs Extended-A
            }),
    };

    /// <summary>Creates the default font configuration (primary + optional fallbacks, OS fallback disabled by default).</summary>
    public static TerminalFontConfiguration CreateDefaultConfiguration(bool useOsFallback = false)
    {
        return new TerminalFontConfiguration(
            Primary,
            FallbackPacks,
            new TerminalFontFallbackOptions { UseOsFallback = useOsFallback });
    }

    private static Stream OpenBaseFont() => OpenResource(BaseResource);

    private static Stream OpenEmojiFont()
    {
        // Q4A: prefer subsetted emoji; fallback to unmodified source if subset was not produced.
        var asm = typeof(UniversalTerminalFonts).GetTypeInfo().Assembly;
        return asm.GetManifestResourceStream(EmojiResource) ?? asm.GetManifestResourceStream(EmojiFallbackResource)
            ?? throw new InvalidOperationException($"Embedded font resource not found: {EmojiResource} or {EmojiFallbackResource}");
    }

    private static Stream OpenResource(string name)
    {
        var asm = typeof(UniversalTerminalFonts).GetTypeInfo().Assembly;
        var stream = asm.GetManifestResourceStream(name);
        if (stream is null)
        {
            throw new InvalidOperationException($"Embedded font resource not found: {name}");
        }

        return stream;
    }
}
