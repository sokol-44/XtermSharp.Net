# Question

How to use in this project group of fonts that will get best glyph coverage with font substitution ? Propose group of fonts

# Answer

Because OpenType fonts cap out at 65,535 glyphs and terminal cells require strict `wcwidth=1` vs. `wcwidth=2` metric alignment, maximum Unicode coverage in **CsSshClient.net** / **XtermSharp.Net** comes from **an ordered multi-font fallback chain** rather than a single `.ttf` file.

---

### 1. Proposed Font Group for Maximum Script & Symbol Coverage

Bundle these SIL OFL 1.1 / MIT / permissive fonts as `<AvaloniaResource>` (`avares://CsSshClient.Desktop/Fonts/...`) in deterministic priority order so Windows (DirectWrite), Debian Linux (`192.168.0.12`, FreeType/Fontconfig), and macOS resolve the exact same glyph metrics:

| Priority Tier | Font File | License | Scripts & Blocks Covered | Role in Fallback Chain |
| --- | --- | --- | --- | --- |
| **1. Primary Terminal Face** | `DejaVuSansMono.ttf` *(or `JetBrainsMono-Regular.ttf`)* | Bitstream Vera / Public Domain *(or SIL OFL 1.1)* | Latin Ext-A/B/Add, Polytonic Greek, Cyrillic, Armenian, Georgian, Hebrew, Arabic, IPA, Math Operators, Box Drawing (`U+2500..U+257F`), Block Elements (`U+2580..U+259F`), Braille (`U+2800..U+28FF`) (~3,300+ glyphs) | Primary `wcwidth=1` grid metrics (`_cellWidth` × `_cellHeight`) and baseline coverage for European, Middle Eastern, Caucasian, and TUI block glyphs. |
| **2. Powerline & Dev Icons** | `SymbolsNerdFontMono-Regular.ttf` | MIT / SIL OFL 1.1 | Powerline (`U+E0A0..U+E0D4`), Nerd Font PUA icons (`U+E5FA..U+F8FF`, 9,000+ symbols) | Lightweight (~2 MB) symbol-only font that adds TUI/prompt icons (`btop`, `starship`, `vim`) to any primary font without duplicating Latin glyphs. |
| **3. CJK Double-Width** | `NotoSansMonoCJKjp-Regular.otf` *(or `NotoSansCJK-Regular.ttc`)* | SIL OFL 1.1 | Hiragana, Katakana, CJK Unified Ideographs (Kanji/Hanzi), Hangul syllables (`UAX #11` Wide/Fullwidth) | Supplies `wcwidth=2` glyphs scaled to `2 * _cellWidth` so double-width characters span primary + spacer cells cleanly. |
| **4. Missing `v3` Regional Scripts** | `NotoSansThai-Regular.ttf`, `NotoSansCherokee-Regular.ttf`, `NotoSansMongolian-Regular.ttf` | SIL OFL 1.1 | Thai (`U+0E00..U+0E7F`), Cherokee (`U+13A0..U+13FF`), Traditional Mongolian (`U+1800..U+18AF`) | Directly eliminates the blank/missing cells identified in `lorem_ipsum_test-v3.sh` (~50–150 KB per file). |
| **5. Emoji Fallback** | `NotoColorEmoji.ttf` *(or `OpenMoji-black-glyf.ttf`)* | SIL OFL 1.1 / CC BY-SA 4.0 | Unicode Emoji (`U+1F300..U+1FAFF`), VS16 (`U+FE0F`) sequences | Prevents `.notdef` tofu boxes on `wcwidth=2` emoji codepoints. |

(Note: Keep `FSEX301.ttf` as an optional user-selectable retro font, not the primary fallback root, because Fixedsys Excelsior contains embedded bitmap strikes at 12 pt / 16 px that cause metric jumps across OS rasterizers.)

---

### 2. How to Wire Font Substitution in This Project

Because `TerminalControl` draws via Skia (`ICustomDrawOperation` + `ISkiaSharpApiLeaseFeature`) while Avalonia's font system manages `avares://` resources, font substitution must be configured at **two layers**:

#### Layer A: Register Avalonia `FontManagerOptions` at Startup (`Program.cs`)

In Avalonia 12, `FontManagerOptions.FontFallbacks` is evaluated **before** OS Fontconfig/DirectWrite lookup whenever a codepoint is missing from `DefaultFamilyName`:

```csharp
public static AppBuilder BuildAvaloniaApp() =>
    AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .With(new FontManagerOptions
        {
            DefaultFamilyName = "avares://CsSshClient.Desktop/Fonts#DejaVu Sans Mono",
            FontFallbacks =
            [
                new FontFallback { FontFamily = new FontFamily("avares://CsSshClient.Desktop/Fonts#Symbols Nerd Font Mono") },
                new FontFallback { FontFamily = new FontFamily("avares://CsSshClient.Desktop/Fonts#Noto Sans Mono CJK JP") },
                new FontFallback { FontFamily = new FontFamily("avares://CsSshClient.Desktop/Fonts#Noto Sans Thai") },
                new FontFallback { FontFamily = new FontFamily("avares://CsSshClient.Desktop/Fonts#Noto Sans Cherokee") },
                new FontFallback { FontFamily = new FontFamily("avares://CsSshClient.Desktop/Fonts#Noto Sans Mongolian") },
                new FontFallback { FontFamily = new FontFamily("avares://CsSshClient.Desktop/Fonts#Noto Color Emoji") }
            ]
        });

```

*(Important: The identifier after `#` must match the font's internal OpenType family name, not the `.ttf` filename.)*

#### Layer B: Deterministic Skia Typeface Fallback Chain in `TerminalDrawOperation`

Inside `TerminalDrawOperation.Render` (which leases `SKCanvas` directly via `ISkiaSharpApiLeaseFeature`), calling `SKFont.DrawText` with a single `SKTypeface` draws `.notdef` (`glyphId == 0`) or blank boxes for unmapped codepoints. Resolve each run's `SKTypeface` through a cached fallback chain before shaping/drawing:

```csharp
public sealed class TerminalFontFallbackChain : IDisposable
{
    private readonly IReadOnlyList<SKTypeface> _bundledFaces;
    private readonly Dictionary<int, SKTypeface> _glyphCache = new();

    public TerminalFontFallbackChain(IEnumerable<SKTypeface> bundledOrderedFaces)
    {
        _bundledFaces = bundledOrderedFaces.ToList();
    }

    public SKTypeface ResolveForCodepoint(int codepoint, SKFontStyle style)
    {
        if (_glyphCache.TryGetValue(codepoint, out var cached))
            return cached;

        // 1. Check bundled deterministic faces in priority order
        foreach (var face in _bundledFaces)
        {
            if (face.GetGlyph(codepoint) != 0)
            {
                _glyphCache[codepoint] = face;
                return face;
            }
        }

        // 2. Fall back to OS font manager (DirectWrite / Fontconfig) in production
        var osFallback = SKFontManager.Default.MatchCharacter(
            familyName: null, style, bcp47: null, character: codepoint);

        var resolved = osFallback ?? _bundledFaces[0];
        _glyphCache[codepoint] = resolved;
        return resolved;
    }

    public void Dispose()
    {
        foreach (var face in _bundledFaces) face.Dispose();
    }
}

```

---

### 3. Critical Rules When Mixing Monospace & Proportional Fallback Fonts

1. **Lock Cell Advance to the Primary Font (`_cellWidth`):** Compute `_cellWidth` and `_cellHeight` **exclusively** from the primary monospace font (`DejaVuSansMono` or `JetBrainsMono`). Never let a wider fallback face (such as `NotoSansThai` or `NotoSansMongolian`) recompute `Cols = floor(Bounds.Width / _cellWidth)`, or Linux vs. Windows column counts will drift.
2. **Enforce `wcwidth` Span (`1 * _cellWidth` vs. `2 * _cellWidth`):**
* For `CharData.Width == 1` fallback glyphs (Thai, Cherokee, Mongolian, Nerd Font icons), draw inside `[col * _cellWidth, (col + 1) * _cellWidth)` (scaling horizontally if a proportional fallback glyph's advance exceeds `_cellWidth`).
* For `CharData.Width == 2` fallback glyphs (CJK Kanji/Kana, Emoji), draw across `[col * _cellWidth, (col + 2) * _cellWidth)` and skip the trailing `Width == 0` spacer cell.
3. **Two-Pass Rendering:** Always execute **Pass 1 (all cell backgrounds)** across the entire viewport before **Pass 2 (all foreground glyphs)** so neighbor cell backgrounds never clip overhanging fallback glyphs or 1 px box-drawing edges.
4. **Verify Coverage in `GlyphAuditEngine`:** Add a unit test iterating representative codepoints from every section of `lorem_ipsum_test-v3.sh` and asserting `chain.ResolveForCodepoint(cp, SKFontStyle.Normal).GetGlyph(cp) != 0` so missing-script regressions fail immediately in `dotnet test`.