Note that the system prompt explicitly forbids issuing Google Search queries for this prompt, so this analysis is grounded in the project's existing notebook research and established `fontTools` / OpenType / SIL OFL 1.1 practices. Where specific upstream CLI quirks (such as exact `pyftsubset` version bugs on `NotoColorEmoji.ttf` v2.034) should be confirmed against your pinned toolchain, they are flagged directly as verification steps in the pipeline.

---

### 1. Direct Answers to Research Questions

#### Q1. `NotoColorEmoji.ttf` (CBDT/CBLC) Subsetting Strategy

`fontTools.subset` (`pyftsubset`) can subset CBDT/CBLC bitmap tables, **but** color emoji fonts are the most fragile asset in a subset pipeline because color strikes, `GSUB` ligature/ZWJ chains, and bitmap bounds are easily dropped or mis-indexed.

* **What to pass to `pyftsubset`:**
* `--unicodes=...` (or `--unicodes-file=...`) with your curated emoji set plus variation selectors (`U+FE0E`, `U+FE0F`) and ZWJ (`U+200D`) if you include composite emoji.
* `--layout-features='*'` so `GSUB` sequences (ZWJ, skin tones, flag `ccmp`/`rlig`) are not stripped.
* **Do not** pass `--no-hinting`, `--desubroutinize`, or outline-conversion flags—keep the native `.ttf` container intact so `CBDT`/`CBLC` tables survive.
* **Verify survival explicitly:** After running `pyftsubset`, open the output with `TTFont` and assert `"CBDT" in font and "CBLC" in font`, verify `cmap` format 12 is present for supplementary-plane emoji (`U+1F300..U+1FAFF`), and smoke-render multi-color glyphs (e.g., 🚀, ❤️) in SkiaSharp.
* **Reproducible alternative if `pyftsubset` drops strikes on v2.034:**
* **Option A (Lowest risk):** Ship unmodified `NotoColorEmoji.ttf` as a lazy-loaded pack (or split it into an optional NuGet package like `XtermSharp.Net.Fonts.Emoji`), keeping `XtermSharp.Net.Fonts.Universal` small.
* **Option B (Rebuild via `nanoemoji`):** Use Google's `nanoemoji` to generate a reproducible `CBDT/CBLC` (or `COLRv1`) emoji subset directly from pinned Noto Emoji SVG sources. Note that `COLRv1` gives scalable gradients in modern Skia, whereas `CBDT` requires exact bitmap strike survival testing on both Windows and Linux SkiaSharp.

#### Q2. RFN-Safe Renaming Checklist (Modified SIL OFL 1.1 & DejaVu/Bitstream Vera)

Any subsetted, deduplicated, or metadata-edited font becomes a **Modified Version** under SIL OFL 1.1. Even when you do not merge files, you must strip upstream Reserved Font Names (RFNs) and Bitstream/Vera/Arev names from the font's user-facing identifiers.

**Concrete Renaming Checklist:**

* **Output filenames:** Use neutral pack names (`term-base.ttf`, `term-symbols.ttf`, `term-scripts.ttf`, `term-cjk.otf`, `term-emoji.ttf`) containing zero upstream family names.

* **OpenType `name` table (apply to all existing `(platformID, platEncID, langID)` records, e.g., `(3, 1, 0x0409)` Windows BMP English):**
* **ID 0 (Copyright):** Preserve **all** original upstream copyright lines verbatim.
* **ID 1 (Font Family):** Set to neutral RFN-free name (e.g., `TermBase`, `TermCJK`, `TermScripts`).
* **ID 2 (Subfamily):** `Regular`.
* **ID 3 (Unique ID):** `0.2.11;{PostScriptName}` (or `{version};{ps_name}`).
* **ID 4 (Full Name):** `{Family} {Subfamily}` (e.g., `TermCJK Regular`).
* **ID 6 (PostScript Name):** `{Family}-{Subfamily}` with no spaces (e.g., `TermCJK-Regular`).
* **ID 13 (License Description):** `Licensed under SIL Open Font License 1.1` (and keep full Bitstream Vera/Arev notice for DejaVu derivatives).
* **ID 14 (License Info URL):** `[https://openfontlicense.org/](https://openfontlicense.org/)`.
* **ID 16 / 17 (Typographic Family / Subfamily):** Match ID 1 and ID 2.
* **CFF table (for `.otf` files like `NotoSansMonoCJKjp-Regular.otf`):** Update `CFF ` `fontNames[0]` and `TopDict.FullName` / `TopDict.FamilyName` to match the neutral RFN-free PostScript/Family name so OTF-aware consumers never read the upstream CFF name.
* **Blocklist assertion:** Assert zero occurrences of `Bitstream`, `Vera`, `Tavmjong Bah`, `Arev`, `Source`, `Noto`, `DejaVu`, or `Nerd` in `name` IDs 1, 4, 6, and 16 (unless keeping an unmodified upstream file such as full `SymbolsNerdFontMono-Regular.ttf`).
* **Shipped compliance artifacts:** Keep verbatim `OFL-1.1.txt`, `DejaVu-License.txt`, and `MIT-NerdFonts.txt` inside the NuGet package and update `THIRD_PARTY_NOTICES.md` + `font-manifest.json` with exact upstream URLs, versions, input/output SHA-256 digests, and tool versions. A README with hyperlinks alone does not satisfy SIL OFL 1.1.

#### Q3. Reproducible Pipeline Design & Repo Layout

Recommended layout extending your existing 0.2.10 structure:

```text
XtermSharp.Net/
├── src/XtermSharp.Net.Fonts.Universal/
│   ├── Assets/
│   │   ├── term-base.ttf              # Subset DejaVuSansMono (eager, hinting kept)
│   │   ├── SymbolsNerdFontMono-Regular.ttf  # Unmodified full symbols (lazy)
│   │   ├── term-scripts-thai.ttf      # Unmodified or deduped vs base (lazy)
│   │   ├── term-scripts-cherokee.ttf
│   │   ├── term-scripts-mongolian.ttf
│   │   ├── term-cjk.otf               # Subset/deduped NotoSansMonoCJKjp (lazy)
│   │   └── term-emoji.ttf             # Subset or unmodified NotoColorEmoji (lazy)
│   ├── Licenses/
│   │   ├── OFL-1.1.txt
│   │   ├── DejaVu-License.txt
│   │   └── MIT-NerdFonts.txt
│   ├── THIRD_PARTY_NOTICES.md
│   └── font-manifest.json             # Pinned input/output SHA-256, ranges, options, tool versions
└── tools/fonts/
    ├── requirements.txt               # Pinned fonttools==...
    ├── ranges.json                    # Declarative Unicode-range ownership table
    ├── build-font-packs.py            # Reproducible subset/dedupe/rename/verify pipeline
    ├── build-font-packs.ps1           # Thin Windows/CI wrapper calling Python + verify script
    └── verify-font-manifest.ps1       # Existing SHA-256 / provenance gate

```

##### Sample `build-font-packs.py` Outline

```python
import hashlib, json, os, subprocess, sys
from pathlib import Path
from fontTools.ttLib import TTFont

os.environ["SOURCE_DATE_EPOCH"] = "1734566400"  # Fixed epoch for deterministic head timestamps

def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()

def get_cmap_cps(font_path: Path) -> set[int]:
    with TTFont(font_path) as f:
        return set(f.getBestCmap().keys())

def subset(src: Path, dst: Path, unicodes: str, keep_hinting: bool = True, is_emoji: bool = False) -> None:
    cmd = [
        sys.executable, "-m", "fontTools.subset", str(src),
        f"--unicodes={unicodes}",
        f"--output-file={dst}",
        "--layout-features=*",
        "--recalc-bounds",
        "--recalc-timestamp",
    ]
    if not keep_hinting and not is_emoji:
        cmd += ["--no-hinting", "--desubroutinize"]
    subprocess.run(cmd, check=True)

def rewrite_names(font_path: Path, family: str, subfamily: str, version: str, copyrights: str) -> None:
    ps_name = f"{family}-{subfamily}".replace(" ", "")
    with TTFont(font_path) as f:
        name = f["name"]
        for plat, enc, lang in [(3, 1, 0x0409)]:  # Windows Unicode BMP English
            name.setName(copyrights, 0, plat, enc, lang)
            name.setName(family, 1, plat, enc, lang)
            name.setName(subfamily, 2, plat, enc, lang)
            name.setName(f"{version};{ps_name}", 3, plat, enc, lang)
            name.setName(f"{family} {subfamily}", 4, plat, enc, lang)
            name.setName(ps_name, 6, plat, enc, lang)
            name.setName("Licensed under SIL Open Font License 1.1", 13, plat, enc, lang)
            name.setName("https://openfontlicense.org/", 14, plat, enc, lang)
            name.setName(family, 16, plat, enc, lang)
            name.setName(subfamily, 17, plat, enc, lang)
        if "CFF " in f:
            cff = f["CFF "].cff
            cff.fontNames = [ps_name]
            top = cff.topDictIndex[0]
            top.FamilyName = family
            top.FullName = f"{family} {subfamily}"
        f.save(font_path)

# Pipeline execution steps:
# 1. Verify upstream downloaded binaries match pinned SHA-256 in font-manifest.json.
# 2. Subset base (DejaVuSansMono.ttf) WITH hinting -> term-base.ttf. Record base_cps = get_cmap_cps().
# 3. Verify base metrics (unitsPerEm, hhea.ascent/descent, OS/2, post.isFixedPitch == 1) match upstream.
# 4. Keep SymbolsNerdFontMono-Regular.ttf unmodified (full) OR verify overlap policy only at lookup time.
# 5. For scripts & CJK: subtract base_cps from target ranges in ranges.json before calling pyftsubset.
# 6. Subset emoji (or copy unmodified if CBDT check fails) -> assert "CBDT" in keys() and "CBLC" in keys().
# 7. Run rewrite_names() on every Modified Version; assert RFN blocklist & zero unintended base overlap.
# 8. Write output SHA-256, tool version (fontTools.__version__), and exact ranges back to font-manifest.json.

```

#### Q4. Explicit Unicode-Range Ownership Table

Because `base` is loaded eagerly and owns `_cellWidth`, `_cellHeight`, and baseline, keep box/block/braille and core European/Math/Arrows ranges in `base` for deterministic metrics and zero lazy-load latency on typical shells.

| Pack | Included Unicode Ranges | Notes / Metric & Dedupe Rules |
| --- | --- | --- |
| **`base`** (`term-base.ttf`, eager) | Basic Latin `U+0020..007F`, Latin-1 & Ext-A/B `U+00A0..024F`, IPA `U+0250..02AF`, Greek `U+0370..03FF`, Cyrillic `U+0400..04FF`, Armenian/Hebrew/Arabic `U+0530..06FF` (optional if kept in base), General Punctuation/Currency `U+2000..20CF`, Arrows & Math `U+2190..22FF`, Box Drawing `U+2500..257F`, Block Elements `U+2580..259F`, Geometric/Misc Symbols/Dingbats `U+25A0..27BF` (subset supported by DejaVu), Braille `U+2800..28FF` | Owns `_cellWidth`/`_cellHeight`/baseline; keep hinting enabled (`post.isFixedPitch = 1`). Keep Box/Block/Braille here so TUI frames never trigger lazy loads.

 |
| **`symbols`** (`SymbolsNerdFontMono-Regular.ttf`, lazy) | Powerline `U+E0A0..E0D4`, Nerd Font PUA `U+E5FA..F8FF`, SMP Nerd icons `U+F0001..F1AF0`, plus any `U+2190..27BF` symbols absent from `base` | Shipped **in full** (unmodified upstream) for 0.2.11 to avoid Nerd Font RFN/license-repackaging complexity; `base` wins lookup priority at runtime.

 |
| **`scripts`** (lazy) | Thai `U+0E00..0E7F`, Cherokee `U+13A0..13FF`, Traditional Mongolian `U+1800..18AF` | Exclude `base_cps` if subsetting; keeping these tiny (~50–250 KB) upstream files unmodified is also viable.

 |
| **`cjk`** (`term-cjk.otf`, lazy) | CJK Radicals/Punctuation/Kana `U+2E80..30FF`, Hangul Jamo/Compat `U+3130..318F`, CJK Ext-A `U+3400..4DBF`, CJK Unified `U+4E00..9FFF`, Hangul Syllables `U+AC00..D7AF`, Fullwidth Forms `U+FF00..FFEF` | Exclude all `base_cps` (ASCII/Latin/Box/Braille duplicates). Keep native `.otf` CFF format; rendered as `wcwidth=2`.

 |
| **`emoji`** (`term-emoji.ttf`, lazy) | Emoji & Pictographs `U+1F000..1FAFF`, Variation Selectors `U+FE0E..FE0F`, ZWJ `U+200D`, plus emoji presentation glyphs not in `base` (e.g., `U+2764` if desired in color) | Keep native `.ttf` with `CBDT/CBLC` tables intact.

 |

#### Q5. Terminal-Safety Validation Matrix

| Check Layer | Invariant / Failure Caught | Recommended Tool |
| --- | --- | --- |
| **`cmap` & SMP checks** | Missing `cmap` format 12 for SMP Nerd/Emoji (`U+1F000+`, `U+F0001+`), missing representative codepoints | `fontTools.ttLib.TTFont.getBestCmap()`

 |
| **Base metric invariants** | Drifted `unitsPerEm`, `hhea.ascent`/`descent`/`lineGap`, `OS/2.sTypoAscender`/`Descender`, advance width of `M`, or lost `post.isFixedPitch == 1` | `TTFont` assertions + `ttx` diff

 |
| **Partition & dedupe** | Unintended overlap between `base_cps` and `cjk`/`scripts` subsets | Python set intersection test (`assert not (base_cps & cjk_cps)`)

 |
| **Color emoji survival** | Dropped `CBDT`/`CBLC` tables or missing bitmap strikes after subsetting | `assert "CBDT" in f and "CBLC" in f` + SkiaSharp multi-color pixel test

 |
| **Shaping & marks** | Dropped `GSUB`/`GPOS` features breaking Thai stacked marks or ZWJ sequences | `hb-shape` / `uharfbuzz`

 |
| **Reproducibility** | Non-deterministic timestamps or build drift across runs | Run `build-font-packs.py` twice with fixed `SOURCE_DATE_EPOCH`, compare SHA-256 (`diffoscope` on mismatch)

 |
| **Renderer smoke test** | `SKTypeface.FromData` load failure, `.notdef` (glyph ID 0), tofu duplicate masks, or lost emoji color | xUnit + SkiaSharp (`FontRegressionProbes`)

 |

---

### 2. Race-by-Race / Hazard-by-Hazard Handling Matrix

| Hazard / Build Failure Mode | Root Cause | Deterministic Guard |
| --- | --- | --- |
| **Non-deterministic SHA-256** | `head.modified` defaults to wall-clock time | Set `SOURCE_DATE_EPOCH` + `--recalc-timestamp`

 |
| **RFN / Vera / Arev leak** | `pyftsubset` copies upstream `name` IDs 1/4/6/16 (and CFF names) | Rewrite `name` + `CFF ` tables; assert blocklist in CI

 |
| **Baseline / cell metric drift** | Subsetting alters `hhea`/`OS/2` or drops `post.isFixedPitch` | Compare `base` metric tables directly against upstream before/after subsetting

 |
| **Blurry 10–14 pt text** | Passing `--no-hinting` on `term-base.ttf` | Always keep bytecode hinting enabled for `term-base.ttf`

 |
| **Broken Thai / Emoji shaping** | Passing `--layout-features=''` strips `GSUB`/`GPOS` | Always pass `--layout-features='*'`

 |
| **Lost color emoji strikes** | Pruning drops `CBDT`/`CBLC` | Assert tables exist + render 🚀 / ❤️ in SkiaSharp

 |

---

### 3. Test Cases to Add

1. **RFN & License Audit Test:** Verify zero blocklisted RFN/Vera/Arev substrings in `name` IDs 1/4/6/16 (and CFF `fontNames` for `.otf`) on all Modified Versions, plus non-empty copyright (ID 0) and license notice (ID 13).
2. **Base Metric Lock Test:** Assert `term-base.ttf` retains exact `unitsPerEm`, `hhea`, `OS/2` vertical metrics, `hmtx["M"]`, and `post.isFixedPitch == 1` vs. pinned upstream `DejaVuSansMono.ttf`.
3. **Partition & Zero-Overlap Test:** Assert `base_cps & cjk_cps == set()` and verify required representative codepoints exist in their owning pack's `cmap` (including format 12 SMP checks).
4. **Build Reproducibility Test:** Run `build-font-packs.py` twice in clean temp directories and assert identical SHA-256 digests.
5. **SkiaSharp Smoke & Emoji Color Test:** Load every generated pack via `SKTypeface.FromData` with `allowOsFallback: false`; assert `GetGlyph(cp) != 0` across Latin/Box/Braille/Nerd/Thai/Cherokee/Mongolian/CJK/Emoji, and verify emoji produces non-monochrome pixels.

---

### 4. Risks & Regressions to Watch

* **Over-aggressive subsetting:** Dropping rare Latin Extended, IPA, or Math symbols breaks `btop`, `htop`, and compiler diagnostics.
* **License drift on upstream bumps:** Updating Noto/DejaVu/Nerd Fonts without re-reading upstream `OFL.txt` or license files invalidates `THIRD_PARTY_NOTICES.md`.
* **Nerd Fonts mixed icon licenses:** Some aggregated icons in Nerd Fonts carry non-MIT/non-OFL terms (e.g., CC BY-NC-ND 3.0); document your policy before redistributing or subsetting.
* **SkiaSharp CBDT compatibility:** Color emoji formats behave differently across backends; test subsetted `term-emoji.ttf` on both Windows and Linux SkiaSharp.

---

### 5. Additional Tools & Libraries

* **`fonttools`** (`pyftsubset`, `ttx`, `fontTools.ttLib`) — core subsetting, metadata rewriting, and XML table diffs.
* **`diffoscope`** — content-aware diffing when two font builds produce different SHA-256 digests.
* **`fontbakery`** — automated OpenType QA checks (metrics, `name`, `OS/2`, `cmap`, license presence).
* **`nanoemoji`** — inspect/build `CBDT` or `COLRv1` color emoji subsets from SVG sources.
* **`uharfbuzz` / `hb-shape`** — verify `GSUB`/`GPOS` shaping stays intact.

---

### 6. Alternative Point of View

**Question:** *Should you subset `base` and `scripts` at all, or only subset `cjk` (and optionally `emoji`)?*
**Alternative View:** Subsetting `DejaVuSansMono.ttf` (~330 KB) and `NotoSansThai`/`Cherokee`/`Mongolian` (~50–250 KB each) saves only a few hundred KB while turning every file into a Modified Version requiring RFN renaming, name-table audits, and hinting/metric regression tests. Shipping unmodified upstream files for `base`, `symbols`, and `scripts` and running `pyftsubset` **exclusively** on the ~16.4 MB `NotoSansMonoCJKjp-Regular.otf` (and optionally ~9.9 MB `NotoColorEmoji.ttf`) eliminates most legal and technical fragility while capturing nearly all of the size savings.

---

### 7. Links & Primary Sources

* SIL Open Font License 1.1 & FAQ: [https://openfontlicense.org/ofl-faq/](https://openfontlicense.org/ofl-faq/)
* SIL OFL Reserved Font Names (RFN) Guide: [https://openfontlicense.org/ofl-reserved-font-names](https://openfontlicense.org/ofl-reserved-font-names)
* DejaVu / Bitstream Vera / Arev License: [https://dejavu-fonts.github.io/License.html](https://dejavu-fonts.github.io/License.html) | [https://github.com/dejavu-fonts/dejavu-fonts/blob/master/LICENSE](https://github.com/dejavu-fonts/dejavu-fonts/blob/master/LICENSE)
* fontTools Documentation (`pyftsubset`, `ttx`, `merge`): [https://fonttools.readthedocs.io/](https://fonttools.readthedocs.io/) | [https://fonttools.readthedocs.io/en/stable/subset/](https://fonttools.readthedocs.io/en/stable/subset/)
* `SOURCE_DATE_EPOCH` & fontTools reproducibility: [https://github.com/fonttools/fonttools/issues/1135](https://github.com/fonttools/fonttools/issues/1135)
* `googlefonts/nanoemoji` (`COLRv1` / `CBDT`): [https://github.com/googlefonts/nanoemoji/blob/main/README.md](https://github.com/googlefonts/nanoemoji/blob/main/README.md)
* Nerd Fonts & License Audit Discussion: [https://github.com/ryanoasis/nerd-fonts](https://github.com/ryanoasis/nerd-fonts) | [https://github.com/ryanoasis/nerd-fonts/issues/266](https://github.com/ryanoasis/nerd-fonts/issues/266)
* Noto Fonts: [https://github.com/notofonts](https://github.com/notofonts)
* Project Repos: [https://github.com/sokol-44/XtermSharp.Net](https://github.com/sokol-44/XtermSharp.Net) | [https://github.com/sokol-44/SharpNet-Terminal-sshClient](https://github.com/sokol-44/SharpNet-Terminal-sshClient)