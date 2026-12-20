# 0.2.11 Implementation Questions / Choices - Font pack subset/dedupe

Source: `docs/projects/20261219-1123-replace-bundled-fonts-with-universal-terminal-font/` (1219).  
Scope rule: this source project item is the only scope of XtermSharp.Net `0.2.11`.
qE research: `research-qE-font-subset-dedupe-pipeline-rfn-and-emoji-cbdt-answer.md` (local copy; use as input; confirm choices below).

Mark selected option with `[x]`. Add rationale under `Comment/Reason:`.

## Q1. What does "Symbols in full" mean?

Context: 0.2.10 bundled Symbols Nerd Font Mono (PUA ranges). Note 02 proposed symbols pack also including Geometric Shapes/Dingbats/Misc Symbols & Math (`U+2190..U+27BF` etc.). qE recommends keeping `SymbolsNerdFontMono-Regular.ttf` unmodified/full (avoids Nerd Font RFN/repackaging complexity) and keeping base as winner at lookup priority; non-PUA symbol ranges can be owned by base.

- [ ] Option A - PUA/Powerline/Nerd only (current 0.2.10 scope, full unmodified Nerd Symbols file/ranges). 
  - Impact: smallest/risk-low; misses 2190-27BF explicit symbol-pack ownership but base may cover many.
- [x] Option B (Recommended by qE) - Ship Symbols Nerd Font Mono **unmodified/full** for PUA/Powerline/Nerd SMP icons; keep box/block/braille/geometric/dingbats/math/arrows in `base` (metric-critical) with deterministic lookup priority (base wins). Add explicit range mapping/tests for 2190-27BF coverage.
  - Impact: matches "symbols in full" with low legal/technical risk; avoids subsetting Nerd font.
- [ ] Option C - Build a separate subsetted symbols pack including 2190-27BF from multiple sources.
  - Impact: more moving parts/RFN work; only if needed.

Comment/Reason:

## Q2. Base subset source/ranges

Context: D5 allows subsetting where needed. Base must remain primary cell-metric font. qE warns subsetting base gives small size win (~few hundred KB) but creates RFN/metric/hinting regression risk; if subsetted, keep hinting enabled and lock metrics.

- [x] Option A - Subset DejaVu Sans Mono into RFN-safe `term-base` covering base ranges from 01/02 (Basic Latin, Latin-1, Latin Ext A/B, IPA, Greek, Cyrillic, punctuation/currency, arrows/math, box drawing, block elements, braille, geometric/dingbats as supported). Keep hinting ON; preserve hhea/OS2/post.isFixedPitch/unitsPerEm/M advance.
  - Impact: honors "Base subsetted" scope; requires strict metric-lock tests and RFN rename.
- [ ] Option B (qE lower-risk alternative) - Keep full DejaVu Sans Mono unmodified as base; subset/dedupe only CJK (+emoji if safe).
  - Impact: much lower risk, but conflicts with explicit "Base subsetted" 0.2.11 scope unless scope is changed.

Comment/Reason:

## Q3. CJK subset ranges / dedupe

Context: CJK is largest (16.4 MB in 0.2.10). JP variant retained. qE: subset CJK and exclude `base_cps` (ASCII/Latin/box/braille duplicates); keep native OTF/CFF; keep GSUB/layout features.

- [x] Option A (Recommended) - Subset Noto Sans Mono CJK JP to terminal-relevant ranges (2E80-30FF, 3130-318F, 3400-4DBF, 4E00-9FFF, AC00-D7AF, FF00-FFEF + needed compatibility/radicals as confirmed) and exclude codepoints already owned by base.
  - Impact: large size reduction; keep JP variant; must verify cmap/glyphs/metrics.
- [ ] Option B - Keep full CJK JP font, only dedupe metadata/build packaging.
  - Impact: misses main size objective.

Comment/Reason:

## Q4. Emoji subset strategy

Context: Noto Color Emoji CBDT/bitmap is 9.8 MB in 0.2.10. qE: CBDT/CBLC subsetting is fragile; if subsetting, keep native TTF + CBDT/CBLC + cmap format 12 + GSUB features, do not use no-hinting/desubroutinize; verify CBDT/CBLC survive and render smoke. Alternatives: keep unmodified emoji (lazy) or rebuild subset via nanoemoji from SVG sources.

- [x] Option A - Subset `NotoColorEmoji.ttf` v2.034 with fontTools keeping CBDT/CBLC/GSUB intact; verify strikes/cmap12/smoke render; fallback to B if broken.
  - Impact: meets "Emoji subsetted" scope if toolchain works; needs explicit verification.
- [ ] Option B - Keep full unmodified Noto Color Emoji (lazy); defer subsetting.
  - Impact: safer; conflicts with explicit "Emoji subsetted" scope.
- [ ] Option C - Rebuild smaller CBDT emoji subset via `nanoemoji` from pinned SVG sources (reproducible but new toolchain).
  - Impact: reproducible; more work/tooling.

Comment/Reason:

## Q5. Build tool/runtime for font pipeline

Context: 03 suggests `pyftsubset`/`fonttools`. qE gives concrete Python pipeline (`fontTools.ttLib`/subset), `SOURCE_DATE_EPOCH`, manifest hash checks.

- [x] Option A (Recommended) - Python + `fonttools` script under `tools/fonts/` (`build-font-packs.py`) + PowerShell wrapper; pinned `requirements.txt`/versions; reproducible hashes.
  - Impact: matches qE; requires Python/fonttools.
- [ ] Option B - PowerShell-only wrapper around CLI commands.
  - Impact: possible but less flexible for name-table/CFF rewriting and cmap inspections.

Comment/Reason:

## Q6. Generated font naming (RFN safety)

Context: SIL OFL modified/subset fonts must not use Reserved Font Names. qE provides checklist.

- [x] Option A (Recommended) - RFN-safe generated filenames/families (e.g. `XtermSharpNetTermBase` / `term-base` etc., final names fixed in implementation), rewrite name IDs 0/1/2/3/4/6/13/14/16/17, update CFF names for OTF, keep upstream copyright/license texts; assert blocklist (`Bitstream`,`Vera`,`Tavmjong Bah`,`Arev`,`DejaVu`,`Noto`,`Source`,`Nerd` as applicable) in modified outputs.
  - Impact: compliant; requires code/resource/test/manifest updates.
- [ ] Option B - Keep upstream file names for subset outputs.
  - Impact: RFN compliance risk.

Comment/Reason:

## Q7. Range ownership / dedupe rule

Context: qE proposes explicit range ownership table and "base wins" lookup.

- [x] Option A (Recommended) - Use qE ownership table as baseline: base owns Latin/Greek/Cyrillic/IPA/punct/currency/arrows/math/box/block/braille/(selected geometric/dingbats); symbols pack is full unmodified Nerd Symbols (PUA/SMP PUA); scripts own Thai/Cherokee/Mongolian; CJK owns JP CJK/Hangul/fullwidth/radicals excluding base_cps; emoji owns emoji pictographs/VS/ZWJ as supported. Non-base subsets exclude `base_cps`.
  - Impact: deterministic, testable.
- [ ] Option B - No dedupe; overlapping ranges allowed.
  - Impact: simpler but misses dedupe/size objective.

Comment/Reason:
