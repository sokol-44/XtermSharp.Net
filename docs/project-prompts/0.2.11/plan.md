# 0.2.11 Plan - Font pack subset/dedupe pipeline

## Source / scope

- Source project: `20261219-1123-replace-bundled-fonts-with-universal-terminal-font` (top workspace repo). Relevant context copied locally: `research-context.md`.
- Decisions baseline: D4/D5/D6 from 1219 decisions (captured in `research-context.md`).
- Inputs used (local copies): `reference-01-best-glyph-coverage.md`, `reference-02-best-glyph-coverage-joined-font.md`, `reference-03-licences.md`.
- qE research answer (local copy): `research-qE-font-subset-dedupe-pipeline-rfn-and-emoji-cbdt-answer.md`.
- Scope rule: **this source project item is the only scope of this version**. No unrelated fixes/features.

## Overview

0.2.10 delivered modular lazy packs and a no-IO Skia renderer, but shipped full upstream font files (no subset/dedupe pipeline). 0.2.11 adds a reproducible subset/dedupe build pipeline and replaces bundled assets with generated RFN-safe subset packs, reducing size while making symbol coverage explicit/full.

## Constraints carried forward

- Renderer API/safety unchanged: bytes/`Func<Stream>` only; no disk/asset IO in `XtermSharp.Net.Skia`; validate/cap/copy/fail closed (D4).
- Primary font owns `_cellWidth`/`_cellHeight`/baseline; fallback glyphs clamped/scaled to `wcwidth` 1/2; two-pass render; procedural box/block/Powerline; spacer/null no-draw (D6).
- D5: prefer unmodified upstream source files as inputs; subset only where needed; RFN-safe names for any modified/subset output; full license texts + `THIRD_PARTY_NOTICES.md`; reproducible build script/manifest with pinned versions/SHA-256.
- Fixedsys Excelsior remains test-only (not bundled).
- qE constraints: modified/subset fonts must be RFN-safe (name IDs 1/4/6/16 + CFF names/file names; keep ID0 copyright, ID13/14 license); keep hinting ON for base; keep `--layout-features='*'`; for emoji keep CBDT/CBLC/cmap12 intact (no desubroutinize/no-hinting hacks); use `SOURCE_DATE_EPOCH`/reproducible build; exclude base codepoints from non-base subsets where safe; verify with fontTools/ttx + SkiaSharp smoke.

## Proposed pack layout (target)

Adapted from 03-licences proposed structure to existing repo layout:

```text
src/XtermSharp.Net.Fonts.Universal/
  Assets/                         # generated subset packs embedded as resources
    term-base.<ttf|otf>           # RFN-safe subset (primary/cell metrics)
    term-symbols.<ttf|otf>        # full symbols pack (PUA/powerline + symbol ranges)
    term-scripts-*.ttf            # script subsets (Thai/Cherokee/Mongolian; extend only by decision)
    term-cjk-jp.<otf|ttf>         # subsetted/deduped CJK JP
    term-emoji.<ttf>              # subsetted emoji (CBDT/bitmap retained unless decided)
  Licenses/                       # full upstream license texts
  THIRD_PARTY_NOTICES.md          # source, version/commit, license, modifications, RFN notice
  font-manifest.json              # pinned input/output hashes + ranges/build metadata
tools/fonts/
  build-font-packs.(ps1|py|sh)    # reproducible build (pyftsubset/fontTools merge as needed)
  verify-font-manifest.ps1        # hash/manifest verification (extend existing)
```

Notes:
- Keep logical pack names stable in code (`base`, `symbols`, `scripts`, `cjk`, `emoji`) even if file names become RFN-safe generated names.
- No single merged all-in-one font.

## Phases / tasks

### T1 - Build pipeline + manifest model
- Add reproducible build script (`tools/fonts/build-font-packs.py` + PS wrapper) that reads pinned local source fonts (or downloads by pinned URL/SHA-256), runs subset/dedupe, emits generated assets + manifest data.
- Pin tool/runtime versions (`fonttools` in `tools/fonts/requirements.txt`) and set `SOURCE_DATE_EPOCH` for deterministic output.
- Record source font version/commit/URL, input SHA-256, output SHA-256, subset unicode ranges, tool versions/options.
- Extend `font-manifest.json` schema (backward-compatible) for generated outputs + source inputs.
- Add/extend verification script to validate outputs against manifest (and RFN/name-table/CBDT sanity where practical).

### T2 - Base subset
- Subset DejaVu Sans Mono (or chosen base source per decision) to terminal base ranges from 01/02 (Latin/Greek/Cyrillic/punctuation/currency/arrows/box drawing/block elements/braille + required controls/spaces as needed).
- Keep hinting ON for base; preserve `unitsPerEm`, hhea/OS2 vertical metrics, `post.isFixedPitch`, and `M` advance (metric-lock test).
- Apply RFN-safe renaming for modified output (name IDs/CFF/file/family) per qE checklist.
- Remove overlap emitted into non-primary packs where dedupe is applied (exclude `base_cps`).

### T3 - Symbols full
- Produce symbols lazy pack with full required symbol coverage (Powerline/Nerd PUA ranges + geometric shapes/dingbats/misc symbols/math arrows/technical symbols as selected in 01/02/decision). Prefer unmodified full `SymbolsNerdFontMono-Regular.ttf` for Nerd/PUA per qE unless decision chooses otherwise.
- Keep lazy-load behavior and range mapping deterministic; base wins on overlap.
- Confirm representative prompt/TUI symbols resolve (glyph-id != 0) without OS fallback.

### T4 - CJK subset/dedupe
- Subset Noto Sans Mono CJK JP to required CJK ranges (Hiragana/Katakana/Hangul/CJK ideographs/fullwidth/forms/radicals as needed) and remove base-overlap codepoints (`base_cps`).
- Keep native OTF/CFF; preserve JP variant (D5 decision context; no regional-variant switch); RFN-safe rename CFF/name tables.
- Record size reduction evidence.

### T5 - Emoji subset
- Subset Noto Color Emoji (CBDT/bitmap retained) to required emoji/pictograph/symbol ranges used by terminal scenarios, keeping CBDT/CBLC/cmap format 12 and GSUB features intact (no desubroutinize/no-hinting hacks).
- Verify CBDT/CBLC presence and SkiaSharp load/render smoke for representative emoji; if v2.034 subset is toolchain-fragile, apply agreed fallback (keep unmodified emoji or nanoemoji rebuild) per Q4 decision.
- Keep fallback/range mapping for representative emoji codepoints; document any unsupported sequences (ZWJ/VS16 shaping limits) explicitly.

### T6 - Wiring, provenance, tests
- Update `UniversalTerminalFonts.cs` resource names/ranges/pack composition for generated RFN-safe assets.
- Update `XtermSharp.Net.Fonts.Universal.csproj` embedded resources.
- Update `THIRD_PARTY_NOTICES.md`, licenses, manifest, and RFN-safe naming notes.
- Update unit tests: glyph coverage, lazy-load isolation, metric lock, no-overlap expectations where practical.
- Add/update deterministic fuzzy/property-style tests for range-mapping and resolver invariants (bounded codepoint sampling, fixed seed).
- Fix all errors found from fuzzy/property-style coverage; expand fuzzy/property-style tests to explore more of the found error types/classes.
- Add qE safety checks: RFN/name-table blocklist test, base metric-lock test, base-vs-pack overlap test, CBDT/CBLC presence test, SkiaSharp load/render smoke for representative corpus.
- Run build/tests/manifest verification; capture size before/after table.

## Verification commands

- `dotnet build XtermSharp.Net.slnx -c Release`
- `dotnet test XtermSharp.Net.slnx -c Release`
- `pwsh -NoProfile -File tools/fonts/verify-font-manifest.ps1`
- `pwsh -NoProfile -File tools/fonts/build-font-packs.ps1` (or documented equivalent) in clean/repro check mode

## Risks / notes

- RFN/legal: modified SIL OFL fonts must not keep reserved names; internal name table/filename/family metadata must be RFN-safe (qE checklist).
- Metrics drift: base subsetting must not change primary cell metrics; keep hinting ON; add explicit test.
- Emoji subset risk: CBDT bitmap emoji subsetting can be tool/version-sensitive; verify CBDT/CBLC/cmap12/render; fallback = keep unmodified emoji or nanoemoji rebuild (per decision).
- Over-aggressive dedupe can remove glyph needed by base/symbol fallback; tests must cover representative ranges.
- "Symbols in full" needs explicit range definition (see implementation questions; qE recommends unmodified full Nerd Symbols file + base-owned symbol ranges).
- qE alternative viewpoint: only subsetting CJK (+emoji) captures most size win with less RFN/metric risk; conflicts with explicit "Base subsetted" scope unless user changes scope.

## Status / notes

- Planning created 2026-12-20. Implementation not started.

## Outcome

- Planning/prompts prepared for XtermSharp.Net `0.2.11` (this project item only). Handoff: execute T1-T6.