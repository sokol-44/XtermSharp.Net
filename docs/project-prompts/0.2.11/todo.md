# 0.2.11 TODO - Font pack subset/dedupe pipeline

## Source / scope

- Source project: `20261219-1123-replace-bundled-fonts-with-universal-terminal-font` (top workspace repo). Relevant context copied locally: `research-context.md`.
- Scope rule: **this source project item is the only scope of this version**. No unrelated fixes/features.

## T1 - Build pipeline + manifest model
- [x] Add reproducible font subset/dedupe build script (`tools/fonts/build-font-packs.py` + PS wrapper) with pinned inputs/options.
- [x] Pin `fonttools` version (`tools/fonts/requirements.txt`) and use `SOURCE_DATE_EPOCH` for reproducible output.
- [x] Extend `font-manifest.json` to record source inputs + generated outputs (SHA-256, ranges, versions/commits, tool).
- [x] Extend `tools/fonts/verify-font-manifest.ps1` to validate generated outputs/inputs.
- [x] Document build/verify commands in plan/notes.

## T2 - Base subset
- [x] Generate RFN-safe subsetted base pack from DejaVu Sans Mono (terminal base ranges), hinting ON.
- [x] Apply RFN-safe rename (name IDs/CFF/file/family) per qE checklist; preserve upstream copyright/license.
- [x] Wire base pack as primary/cell-metric font.
- [x] Add/update tests proving no primary cell-metric drift (unitsPerEm/hhea/OS2/post.isFixedPitch/M advance).

## T3 - Symbols full
- [ ] Define "symbols full" range/ownership (qE table; prefer unmodified full Symbols Nerd Font Mono for PUA/SMP PUA; base owns box/block/braille/symbol ranges as decided).
- [ ] Generate/wire full symbols lazy pack(s) (unmodified full Symbols Nerd Font Mono retained).
- [ ] Add/update tests for representative symbol glyph resolution (no OS fallback).

## T4 - CJK subset/dedupe
- [ ] Generate subsetted/deduped Noto Sans Mono CJK JP pack (keep JP variant, keep CFF/GSUB).
- [ ] Remove base-overlap codepoints from CJK subset where safe (`base_cps` exclusion).
- [ ] Apply RFN-safe rename for modified CJK output (name table + CFF names).
- [ ] Add/update tests for representative CJK/Hiragana/Katakana/Hangul/fullwidth glyph resolution and width behavior.

## T5 - Emoji subset
- [ ] Generate subsetted Noto Color Emoji CBDT/bitmap pack for required ranges (keep CBDT/CBLC/cmap12/GSUB intact).
- [ ] Verify CBDT/CBLC presence and SkiaSharp emoji load/render smoke; fallback not needed (subset OK).
- [ ] Wire emoji lazy pack and update range mapping.
- [ ] Add/update tests for representative emoji glyph resolution; document sequence limitations (ZWJ/VS16).

## T6 - Wiring / provenance / tests / evidence
- [ ] Update `UniversalTerminalFonts.cs`, csproj embedded resources, and pack/range mapping.
- [ ] Update `THIRD_PARTY_NOTICES.md`, licenses, manifest, and RFN-safe naming notes.
- [ ] Update unit tests (coverage, lazy-load isolation, metrics, spacer/null invariants as affected).
- [ ] Add RFN/name-table/CFF blocklist test for modified outputs.
- [ ] Add base metric-lock + base-vs-pack overlap (dedupe) tests.
- [ ] Add CBDT/CBLC presence + representative emoji load/render smoke test.
- [ ] Add/update deterministic fuzzy/property-style tests for range mapping/resolver invariants.
- [ ] Fix all errors found from fuzzy/property-style coverage (none found; fuzz expanded).
- [ ] Expand fuzzy/property-style tests to explore more of the found error types/classes (boundaries/cache/base-wins/PUA/CJK/emoji edges).
- [ ] Run `dotnet build XtermSharp.Net.slnx -c Release` (0 warnings, 0 errors).
- [ ] Run `dotnet test XtermSharp.Net.slnx -c Release` (100+100 core, 14+14 Skia, 115+115 Avalonia passed).
- [ ] Run manifest verification script (`verify-font-manifest.ps1` OK for all outputs+sources).
- [ ] Record before/after size/deduplication evidence (base 340712->244944, CJK 16424156->14098604, emoji 9867108->7007252; total 29324256->24454080, -16.6%).
- [ ] Confirm source-project scope rule satisfied (no unrelated changes).