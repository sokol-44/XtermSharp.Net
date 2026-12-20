# 0.2.11 TODO - Font pack subset/dedupe pipeline

## Source / scope

- Source project: `20261219-1123-replace-bundled-fonts-with-universal-terminal-font` (top workspace repo). Relevant context copied locally: `research-context.md`.
- Scope rule: **this source project item is the only scope of this version**. No unrelated fixes/features.

## T1 - Build pipeline + manifest model
- [ ] Add reproducible font subset/dedupe build script (`tools/fonts/build-font-packs.py` + PS wrapper) with pinned inputs/options.
- [ ] Pin `fonttools` version (`tools/fonts/requirements.txt`) and use `SOURCE_DATE_EPOCH` for reproducible output.
- [ ] Extend `font-manifest.json` to record source inputs + generated outputs (SHA-256, ranges, versions/commits, tool).
- [ ] Extend `tools/fonts/verify-font-manifest.ps1` to validate generated outputs/inputs.
- [ ] Document build/verify commands in plan/notes.

## T2 - Base subset
- [ ] Generate RFN-safe subsetted base pack from DejaVu Sans Mono (terminal base ranges), hinting ON.
- [ ] Apply RFN-safe rename (name IDs/CFF/file/family) per qE checklist; preserve upstream copyright/license.
- [ ] Wire base pack as primary/cell-metric font.
- [ ] Add/update tests proving no primary cell-metric drift (unitsPerEm/hhea/OS2/post.isFixedPitch/M advance).

## T3 - Symbols full
- [ ] Define "symbols full" range/ownership (qE table; prefer unmodified full Symbols Nerd Font Mono for PUA/SMP PUA; base owns box/block/braille/symbol ranges as decided).
- [ ] Generate/wire full symbols lazy pack(s).
- [ ] Add/update tests for representative symbol glyph resolution (no OS fallback).

## T4 - CJK subset/dedupe
- [ ] Generate subsetted/deduped Noto Sans Mono CJK JP pack (keep JP variant, keep CFF/GSUB).
- [ ] Remove base-overlap codepoints from CJK subset where safe (`base_cps` exclusion).
- [ ] Apply RFN-safe rename for modified CJK output (name table + CFF names).
- [ ] Add/update tests for representative CJK/Hiragana/Katakana/Hangul/fullwidth glyph resolution and width behavior.

## T5 - Emoji subset
- [ ] Generate subsetted Noto Color Emoji CBDT/bitmap pack for required ranges (keep CBDT/CBLC/cmap12/GSUB intact).
- [ ] Verify CBDT/CBLC presence and SkiaSharp emoji load/render smoke; apply agreed fallback if toolchain-fragile (keep unmodified or nanoemoji rebuild).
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
- [ ] Fix all errors found from fuzzy/property-style coverage.
- [ ] Expand fuzzy/property-style tests to explore more of the found error types/classes.
- [ ] Run `dotnet build XtermSharp.Net.slnx -c Release`.
- [ ] Run `dotnet test XtermSharp.Net.slnx -c Release`.
- [ ] Run manifest verification script.
- [ ] Record before/after size/deduplication evidence.
- [ ] Confirm source-project scope rule satisfied (no unrelated changes).