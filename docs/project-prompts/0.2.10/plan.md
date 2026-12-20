# 0.2.10 Plan - Universal terminal fonts

## Source / scope

- Source project: `../../../../docs/projects/20261219-1123-replace-bundled-fonts-with-universal-terminal-font/README.md` (top workspace repo)
- Decisions: `../../../../docs/projects/20261219-1123-replace-bundled-fonts-with-universal-terminal-font/decisions.md`
- Research: `../../../../docs/projects/20261219-1123-replace-bundled-fonts-with-universal-terminal-font/research/questions-index.md` (qA-qD)
- Scope rule: **this source project item is the only scope of this version**. No unrelated fixes/features, no opportunistic refactors outside the font/rendering/packaging/API surface required by this item.

## Overview

Move terminal font rendering from Avalonia-coupled Skia drawing to a framework-neutral Skia renderer package with deterministic fallback and modular font packs. Default fonts become embedded pack bytes (no runtime file/asset-path dependency in renderer). Avalonia control becomes thin glue.

## Architecture (selected)

- Packages / deps (one-way): `XtermSharp.Net` <- `XtermSharp.Net.Skia` <- `XtermSharp.Net.Avalonia`; `XtermSharp.Net.Fonts.Universal` provides default embedded pack bytes (no-IO accessor), consumed by host/glue.
- `XtermSharp.Net.Skia` owns: font source model, fallback resolver, glyph-id checks, lazy pack cache, cell-metric calculation (primary face only), two-pass draw commands/rendering helpers, procedural box/block/Powerline geometry.
- `XtermSharp.Net.Skia` must NOT: read files, resolve `avares://`, depend on Avalonia, or accept raw path/SKTypeface/SKData public inputs.
- `XtermSharp.Net.Avalonia` owns: Avalonia control/property wiring, measure/arrange invalidation, passing configured font source/pack bytes to Skia renderer; optional compatibility shim for existing `FontFamily`.
- `XtermSharp.Net.Fonts.Universal` owns: embedded font bytes/resources + manifest/metadata accessor (version/license/source/hash metadata exposed for notices/tests).

## Public API / safety rules

- Accepted public renderer inputs: `ReadOnlyMemory<byte>` and `Func<Stream>` only.
- Renderer copies bytes before parse (`SKData.CreateCopy` / read stream fully), creates and owns `SKTypeface`/`SKData`; caller may release buffer/close stream after call.
- No public raw-path API; no public `SKTypeface`/`SKData` escape hatch.
- Validate all inputs (null/empty/length/ranges/format); cap max font bytes/stream length; fail closed with no partial state mutation on load/parse failure.
- OS fallback tail (`SKFontManager` match) is configurable: enabled in prod, disabled in deterministic tests.

## Font packs (selected)

- Hybrid modular packs, lazy by Unicode range; base eager.
- Primary/cell-metric face: DejaVu Sans Mono.
- Packs (initial): `base` (DejaVu Sans Mono), `symbols` (Symbols Nerd Font Mono), `scripts` (Noto Sans Thai + Cherokee + Mongolian; extend only if justified), `cjk` (Noto Sans Mono CJK JP), `emoji` (Noto Color Emoji CBDT/bitmap).
- D5=A: prefer unmodified upstream files; subset only heavy CJK/emoji where needed. RFN-safe names for any modified/subset fonts.
- Fixedsys Excelsior is test-only for 0.2.7 glyph harness/baselines; not bundled in generated packages.

## Phases / tasks

### T1 - Package/project scaffolding + API skeleton
- Add `XtermSharp.Net.Skia` and `XtermSharp.Net.Fonts.Universal` projects to solution; wire refs/deps (no Avalonia dep in Skia; no disk IO).
- Define font-source/pack/fallback abstractions and ownership model (bytes/Func<Stream> only).
- Add guardrail tests for API surface (no path/SKTypeface/SKData public input).

### T2 - Skia renderer extraction (no-IO, deterministic metrics)
- Extract/refactor rendering logic from `XtermSharp.Net.Avalonia/Controls/TerminalControl.cs` into `XtermSharp.Net.Skia`.
- Implement primary-face metric lock (`_cellWidth`/`_cellHeight`/baseline) and fallback resolver (glyph-id != 0, lazy cache, ordered packs).
- Implement two-pass rendering, `wcwidth` 1/2 clamp/scale/center, spacer/null skip, deterministic unresolved-glyph placeholder.
- Implement procedural pixel-snapped box/block/Powerline geometry.

### T3 - Default universal font packs + provenance
- Add `XtermSharp.Net.Fonts.Universal` embedded packs + manifest/accessor.
- Add `THIRD_PARTY_NOTICES.md` and full license texts for shipped fonts; record source/version/commit/SHA-256.
- Add reproducible build script/manifest for generated/subset packs (only heavy CJK/emoji subset if needed); ensure RFN-safe naming for modified outputs.
- Keep Fixedsys out of runtime packages (test-only).

### T4 - Avalonia glue + compatibility
- Update `XtermSharp.Net.Avalonia` to use `XtermSharp.Net.Skia` renderer and default universal packs.
- Keep `FontFamily` as compatibility shim (maps to primary font source where feasible) but do not use it as renderer fallback source.
- Remove bundled runtime font assets from Avalonia package; ensure no `avares://` font loading remains in renderer path.

### T5 - Verification / harness integration
- Gate 1 (CI, deterministic): `.notdef`/glyph-id checks for representative corpus; lazy-pack load isolation; cell-metric lock; wcwidth/spacer invariants; SGR fg/bg sanity.
- Gate 2 (CI): structural ink/seam/null probes (box/block seams, +1px bridge, null/space/U+2800 zero-ink).
- Gate 3 (targeted/manual): ink-cropped perceptual diff/shaping diagnostics via glyph harness; Thai combining / Arabic-Hebrew shaping smoke (SKShaper path) as targeted check.
- Add/extend fixture matrix for universal-font packs and integrate with 1215 harness report schema where practical.

## Verification commands

- `dotnet build XtermSharp.Net.sln -c Release`
- `dotnet test XtermSharp.Net.sln -c Release`
- Targeted test filters for new font/renderer tests (added in T5) with OS fallback disabled.
- Manual: run glyph harness scenarios relevant to box/block/CJK/emoji/scripts and confirm no metric drift.

## Risks / notes

- CJK/emoji pack size/startup: mitigate via lazy load + subsetting only heavy packs (D5=A).
- OpenType 65,535 glyph cap: do not merge into one "all-in-one" font.
- Han-unification: JP variant selected (coverage OK; regional glyph-style tradeoff).
- Native parser risk: no path API; trusted/pinned default packs; validate/cap inputs; fail closed.

## Status / notes

- T1-T5 implemented: Skia renderer package + Fonts.Universal bundled packs (DejaVu Sans Mono base; Symbols Nerd Font Mono; Noto Sans Thai/Cherokee/Mongolian; Noto Sans Mono CJK JP Sans2.004; Noto Color Emoji v2.034 CBDT) + Avalonia wired as thin glue.
- Bundled runtime font assets removed from Avalonia; default comes from XtermSharp.Net.Fonts.Universal.
- All selected 0.2.10 packs bundled with licenses/SHA-256 manifest; manifest verification passes.
- Gate 3 deterministic smoke: representative Thai/Cherokee/Mongolian/Hiragana/Katakana/Hangul/CJK/emoji codepoints resolve to bundled fallback packs (Skia test). Full manual ink-cropped perceptual diff not automated in this session.
- Known limitation: renderer draws per-rune via SKFont (no SKShaper/Harfbuzz shaping path), so Arabic/Hebrew/complex combining shaping is not implemented; Arabic/Hebrew fonts not bundled (not in selected 0.2.10 pack set).
- 0.2.10 lightweight tag exists on 17cf9a2 (pushed, protected); cannot be moved to later commits due to GitHub tag-protection rule. Latest verified code is on main.
- Fixedsys Excelsior remains test-only (not bundled).

## Outcome

- Planning/prompts prepared. Implementation not started in this version doc.
- Handoff target: XtermSharp.Net `0.2.10` execution tasks (T1-T5) on this source item only.
