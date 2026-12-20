# 0.2.11 Research Context (self-contained)

This file consolidates relevant context for XtermSharp.Net `0.2.11` so the version folder does not depend on links to the top workspace repo.

## Source project

- Project: `20261219-1123-replace-bundled-fonts-with-universal-terminal-font` (top repo `sokol-44/SharpNet-Terminal-sshClient`)
- Parent milestone implemented: `0.2.10-universal-terminal-fonts` (Skia renderer + modular lazy font packs, bytes/`Func<Stream>` no-IO API, DejaVu Sans Mono primary, Symbols/Noto scripts/Noto Sans Mono CJK JP/Noto Color Emoji CBDT packs).
- Scope rule: **this source project item is the only scope of this version**. No unrelated fixes/features.

## 0.2.11 goal (from project README)

Finish the 1219 "modular, lazy-loaded, no-duplicates" font-pack goal by making font packs reproducibly subsetted/deduped (smaller generated DLL/package payload) while keeping/expanding glyph coverage required for terminal use.

Planned changes:
- Dedup/subset build pipeline (reproducible script; pinned source versions/commits + SHA-256 inputs/outputs; manifest).
- Base subsetted (primary cell-metric font subset for terminal base ranges; no runtime metrics drift).
- Symbols in full / symbols packs in full (full terminal symbol coverage: Powerline/Nerd/PUA + geometric/dingbats/misc symbols/math ranges as needed; lazy pack).
- CJK subsetted/deduped (remove overlap with base; keep required CJK ranges; JP variant decision preserved).
- Emoji subsetted (keep required emoji/pictograph ranges; bitmap/CBDT choice preserved unless changed by explicit decision).
- Size/deduplication realized (measurable before/after asset sizes recorded in verification).
- All errors found from fuzzy/property-style coverage fixed; fuzzy/property-style tests updated to explore more found error types/classes.

## Key decisions carried forward (1219 decisions)

- D1 Packaging: hybrid modular packs, lazy-loaded by Unicode range (base eager; symbols/scripts/CJK/emoji lazy). No giant merged all-in-one font.
- D2 Fallback owner: `XtermSharp.Net.Skia` renderer owns deterministic fallback (glyph-id check + lazy pack cache). Avalonia not fallback source for Skia drawing.
- D3 Cell metrics: primary monospace face owns `_cellWidth`/`_cellHeight`/baseline only; never recompute cols from fallback. Enforce `wcwidth` 1/2 spans; two-pass rendering (backgrounds then glyphs); skip `CharData.Null`/spacer glyph draws.
- D4 API/architecture: 4 packages (`XtermSharp.Net` <- `XtermSharp.Net.Skia` <- `XtermSharp.Net.Avalonia` + `XtermSharp.Net.Fonts.Universal`). Renderer no disk/asset IO; public API accepts only `ReadOnlyMemory<byte>` + `Func<Stream>`; renderer copies/owns SKData/SKTypeface; no path/SKTypeface/SKData public escape hatches. Inputs treated as untrusted (validate/cap/copy/fail closed).
- D5 Licensing/build: ship full license texts + `THIRD_PARTY_NOTICES.md`; RFN-safe names for any modified/subset fonts; prefer unmodified upstream files, subset only heavy CJK/emoji where needed (0.2.11 expands this into actual pipeline); reproducible build script + pinned source versions/SHA-256.
- D6 Box/block/Powerline: procedural pixel-snapped Skia geometry.
- D7a Ownership: bytes/Func<Stream> only; renderer owns copied native objects.
- D7b CJK variant: JP (`NotoSansMonoCJKjp`) default (regional Han glyph style tradeoff).
- D7c Emoji: Noto Color Emoji CBDT/bitmap.

## Local reference copies

- `reference-01-best-glyph-coverage.md` (coverage/fallback-chain intent)
- `reference-02-best-glyph-coverage-joined-font.md` (modular pack split + dedupe idea)
- `reference-03-licences.md` (license/RFN/proposed build layout)
- `research-qE-font-subset-dedupe-pipeline-rfn-and-emoji-cbdt-answer.md` (qE answer: CBDT subsetting, RFN checklist, pipeline, range ownership, validation matrix)