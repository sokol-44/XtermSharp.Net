# Question

Is there a way to prepare from above files  set of fonts files that will be (example, you can propose other)
- base / common glyphs
- all of CJK
- anything else
In that way that we will remove duplicates to save space, and enable loading another glyph set only when needed

# Answer

Yes—you can slice and deduplicate those fonts into **modular, lazy-loaded Unicode "packs"** using **`fonttools` (`pyftsubset`)** and **`fontTools.merge`** (Python). This is the same strategy used by Google Fonts (`unicode-range` subsetting) and modern cross-platform apps to keep the base binary small while achieving near-complete Unicode coverage on demand.

### 1. Proposed Modular Font Pack Architecture (Zero Duplicate Glyphs)

Instead of bundling several overlapping multi-megabyte `.ttf`/`.otf` files, partition them into **non-overlapping Unicode block sets** ordered by frequency in terminal sessions:

| Pack File (`.ttf` / `.otf`) | Included Unicode Ranges & Scripts | Approximate Size | Loading Policy |
| --- | --- | --- | --- |
| **1. `term-base.ttf**` *(Built-in core)* | Basic Latin (`U+0020..007F`), Latin-1 & Ext-A/B (`U+00A0..024F`), Greek (`U+0370..03FF`), Cyrillic (`U+0400..04FF`), General Punctuation, Currency, Arrows, Box Drawing (`U+2500..257F`), Block Elements (`U+2580..259F`), Braille (`U+2800..28FF`) | **~120–250 KB** | **Always loaded at startup**; defines `_cellWidth` / `_cellHeight` metrics. |
| **2. `term-symbols.ttf**` *(Lazy Pack 1)* | Powerline (`U+E0A0..E0D4`), Nerd Font PUA icons (`U+E5FA..F8FF`), Geometric Shapes, Dingbats, Misc Symbols & Math (`U+2190..27BF`) | **~400–800 KB** | Load on first PUA/symbol codepoint (`cp >= 0x2190` or `0xE000..0xF8FF`). |
| **3. `term-scripts.ttf**` *(Lazy Pack 2)* | Arabic (`U+0600..06FF`), Hebrew (`U+0590..05FF`), Thai (`U+0E00..0E7F`), Georgian, Armenian, Cherokee (`U+13A0..13FF`), Traditional Mongolian (`U+1800..18AF`), IPA (`U+0250..02AF`) | **~150–350 KB** | Load on demand when any non-European LTR/RTL script codepoint arrives. |
| **4. `term-cjk.otf**` *(Lazy Pack 3)* | Hiragana & Katakana (`U+3040..30FF`), CJK Unified Ideographs (`U+4E00..9FFF`), Hangul Syllables (`U+AC00..D7AF`), Fullwidth Forms (`U+FF00..FFEF`) | **~4–12 MB** *(compressed)* | Load on demand **only** when a `wcwidth=2` CJK codepoint is decoded (`cp >= 0x2E80`). |
| **5. `term-emoji.ttf**` *(Lazy Pack 4)* | Emoji & Pictographs (`U+1F300..1FAFF`), VS16 (`U+FE0F`) | **~2–10 MB** | Load on demand when a supplementary-plane emoji codepoint is decoded (`cp >= 0x1F000`). |

---

### 2. How to Deduplicate & Build the Packs (`fonttools`)

Using `pyftsubset` and `fontTools.merge`, you can strip overlapping codepoints from every secondary font **before** merging, guaranteeing each codepoint exists in exactly one pack:

```bash
pip install fonttools brotli

# Step 1: Extract the core terminal base from DejaVuSansMono (or JetBrainsMono)
pyftsubset DejaVuSansMono.ttf \
  --unicodes="U+0020-007F,U+00A0-024F,U+0370-04FF,U+2000-206F,U+2500-259F,U+2800-28FF" \
  --output-file=term-base.ttf \
  --layout-features='*' \
  --no-hinting \
  --desubroutinize

# Step 2: Record exact codepoints already in term-base.ttf so secondary packs exclude them
# (In Python using fontTools.ttLib.TTFont)
python - << 'EOF'
from fontTools.ttLib import TTFont
base_cps = set(TTFont("term-base.ttf").getBestCmap().keys())
with open("exclude_base.txt", "w") as f:
    f.write(",".join(f"U+{cp:04X}" for cp in sorted(base_cps)))
EOF

# Step 3: Build term-scripts.ttf excluding everything already in term-base.ttf
pyftsubset DejaVuSansMono.ttf \
  --unicodes="U+0250-02AF,U+0530-06FF,U+10A0-10FF" \
  --output-file=sub-dejavu-scripts.ttf

pyftsubset NotoSansThai-Regular.ttf --unicodes="U+0E00-0E7F" --output-file=sub-thai.ttf
pyftsubset NotoSansCherokee-Regular.ttf --unicodes="U+13A0-13FF" --output-file=sub-cherokee.ttf
pyftsubset NotoSansMongolian-Regular.ttf --unicodes="U+1800-18AF" --output-file=sub-mongolian.ttf

# Merge non-overlapping subsets into a single file (verify same unitsPerEm or normalize first)
fonttools merge sub-dejavu-scripts.ttf sub-thai.ttf sub-cherokee.ttf sub-mongolian.ttf \
  --output-file=term-scripts.ttf

# Step 4: Build term-cjk.otf (subset to remove ASCII/Latin duplicates already in term-base.ttf)
pyftsubset NotoSansMonoCJKjp-Regular.otf \
  --unicodes="U+3000-30FF,U+3130-318F,U+3400-4DBF,U+4E00-9FFF,U+AC00-D7AF,U+FF00-FFEF" \
  --output-file=term-cjk.otf

```

> **Note on `fonttools merge`:** All fonts merged into a single `.ttf`/`.otf` should share the same `unitsPerEm` (typically `1000` for OpenType/CFF or `2048` for TrueType). If a source font differs (e.g., `1000` vs. `2048`), normalize it first using `fontTools.ttLib.scaleUpem`—or keep the packs as separate files inside a single `.zip` / directory per category if you prefer zero metric-scaling effort.

---

### 3. Lazy-Loading Only Needed Packs at Runtime (C# / SkiaSharp)

Instead of calling `SKTypeface.FromStream` for all 15+ MB of CJK/Emoji/Symbols at startup, map **Unicode codepoint ranges to lazy pack loaders** in `TerminalFontFallbackChain`. A pack's bytes are read from `avares://` (or disk) and parsed by Skia **only the first time a matching codepoint is actually rendered**:

```csharp
using System;
using System.Collections.Generic;
using System.IO;
using Avalonia.Platform;
using SkiaSharp;

public sealed class LazyFontPack
{
    public string Name { get; }
    private readonly Func<int, bool> _coversRange;
    private readonly Uri _resourceUri;
    private SKTypeface? _typeface;
    private bool _loadAttempted;

    public LazyFontPack(string name, Uri resourceUri, Func<int, bool> coversRange)
    {
        Name = name;
        _resourceUri = resourceUri;
        _coversRange = coversRange;
    }

    public bool MightContain(int codepoint) => _coversRange(codepoint);

    public SKTypeface? GetOrLoad()
    {
        if (_loadAttempted) return _typeface;
        _loadAttempted = true;

        if (!AssetLoader.Exists(_resourceUri)) return null;
        using Stream stream = AssetLoader.Open(_resourceUri);
        // Copy to SKData so Skia owns the native buffer safely after Stream disposal
        using var data = SKData.Create(stream);
        _typeface = SKTypeface.FromData(data);
        return _typeface;
    }

    public void Dispose() => _typeface?.Dispose();
}

```

Wire the packs in `TerminalFontFallbackChain`:

```csharp
var lazyPacks = new[]
{
    new LazyFontPack("symbols", new Uri("avares://CsSshClient.Desktop/Fonts/term-symbols.ttf"),
        cp => cp is (>= 0x2190 and <= 0x27BF) or (>= 0xE000 and <= 0xF8FF)),

    new LazyFontPack("scripts", new Uri("avares://CsSshClient.Desktop/Fonts/term-scripts.ttf"),
        cp => cp is (>= 0x0250 and <= 0x02AF) or (>= 0x0530 and <= 0x06FF)
                 or (>= 0x0E00 and <= 0x0E7F) or (>= 0x10A0 and <= 0x10FF)
                 or (>= 0x13A0 and <= 0x13FF) or (>= 0x1800 and <= 0x18AF)),

    new LazyFontPack("cjk", new Uri("avares://CsSshClient.Desktop/Fonts/term-cjk.otf"),
        cp => cp is (>= 0x3000 and <= 0x30FF) or (>= 0x3130 and <= 0x318F)
                 or (>= 0x3400 and <= 0x9FFF) or (>= 0xAC00 and <= 0xD7AF)
                 or (>= 0xFF00 and <= 0xFFEF)),

    new LazyFontPack("emoji", new Uri("avares://CsSshClient.Desktop/Fonts/term-emoji.ttf"),
        cp => cp is >= 0x1F000 and <= 0x1FAFF)
};

```

In `ResolveForCodepoint(int cp, SKFontStyle style)`:

1. Check the already-loaded `term-base.ttf` first (covers >99% of ASCII/Latin/Cyrillic/Box/Braille frames with zero lazy-load overhead).
2. If `GetGlyph(cp) == 0`, iterate `lazyPacks.Where(p => p.MightContain(cp))`, call `pack.GetOrLoad()`, and cache `cp -> typeface` if `face.GetGlyph(cp) != 0`.
3. Only if no bundled pack covers `cp`, fall back to `SKFontManager.Default.MatchCharacter(cp)`.

---

### 4. Practical Benefit & Licensing Check

* **Startup footprint:** A typical English/Polish/European SSH session only loads **`term-base.ttf` (~200 KB)** into RAM; CJK (`term-cjk.otf`) and Emoji (`term-emoji.ttf`) are never touched unless you `cat` a file containing them.
* **License compliance:** `pyftsubset` and `fonttools merge` preserve the SIL OFL 1.1 / Bitstream Vera copyright notices; keep the original font licenses alongside your subsetted packs (and do **not** use a Reserved Font Name when publishing modified SIL OFL fonts—naming them `term-base`, `term-scripts`, `term-cjk` avoids that cleanly).