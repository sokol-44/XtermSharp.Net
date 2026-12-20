# 0.2.10 TODO - Universal terminal fonts

Source project: `../../../../docs/projects/20261219-1123-replace-bundled-fonts-with-universal-terminal-font/README.md` (top workspace repo).
Decisions: `../../../../docs/projects/20261219-1123-replace-bundled-fonts-with-universal-terminal-font/decisions.md`.

Scope rule: **this source project item is the only scope of this version**. No unrelated fixes/features.

## T1 - Package/project scaffolding + API skeleton
- [x] Add `XtermSharp.Net.Skia` project (no Avalonia dependency, no disk/asset IO).
- [x] Add `XtermSharp.Net.Fonts.Universal` project (embedded pack bytes + manifest/accessor, no-IO).
- [x] Wire solution/project references (one-way deps: core <- Skia <- Avalonia; fonts package consumable by host/glue).
- [x] Define public renderer font-source API accepting only `ReadOnlyMemory<byte>` / `Func<Stream>`.
- [x] Enforce safety rules: validate inputs, cap max size, copy before parse, fail closed (no partial state).
- [x] Add API-surface guardrail tests (no public raw path / `SKTypeface` / `SKData` input).

## T2 - Skia renderer extraction (no-IO, deterministic metrics)
- [x] Extract font resolve/measure/render path from `XtermSharp.Net.Avalonia/Controls/TerminalControl.cs` into `XtermSharp.Net.Skia`.
- [x] Implement primary-face-only cell metric lock (`_cellWidth`/`_cellHeight`/baseline not recomputed by fallback).
- [x] Implement deterministic fallback resolver (glyph-id != 0, ordered packs, lazy cache; configurable OS fallback tail).
- [x] Implement two-pass rendering (backgrounds, then glyphs) and spacer/`CharData.Null` no-draw rule.
- [x] Implement `wcwidth` 1/2 clamp/scale/center into cell spans.
- [x] Implement procedural pixel-snapped box/block/Powerline geometry (basic box/block set; extendable).
- [x] Implement deterministic unresolved-glyph placeholder.

## T3 - Default universal font packs + provenance
- [ ] Select/package base pack: DejaVu Sans Mono (primary metrics).
- [x] Package lazy packs: Symbols Nerd Font Mono (v3.5.1) + Noto Sans Thai/Cherokee/Mongolian (notofonts.github.io hinted static) + Noto Sans Mono CJK JP (Sans2.004, unmodified OTF) + Noto Color Emoji (v2.034 CBDT/bitmap) bundled with licenses + SHA-256 in manifest.
- [ ] Apply D5=A: keep upstream files unmodified where possible; subset only heavy CJK/emoji if needed; RFN-safe names for any modified outputs.
- [ ] Add full license texts and `THIRD_PARTY_NOTICES.md` (source/version/commit/copyright/SHA-256/RFN declarations).
- [x] Add reproducible verification script + manifest for shipped packs (	ools/fonts/verify-font-manifest.ps1, ont-manifest.json).
- [ ] Confirm Fixedsys Excelsior is test-only (not bundled in generated packages/runtime).

## T4 - Avalonia glue + compatibility
- [ ] Update `XtermSharp.Net.Avalonia` to consume `XtermSharp.Net.Skia` + default universal packs.
- [ ] Keep Avalonia `FontFamily` as compatibility shim only (no renderer fallback ownership).
- [ ] Remove bundled runtime font assets/`avares://` font-loading path from Avalonia renderer flow.
- [ ] Confirm Avalonia control remains thin glue (no font file IO / no fallback logic ownership).

## T5 - Verification / harness integration
- [x] Gate 1: deterministic `.notdef`/glyph-id corpus test (OS fallback disabled) (ASCII corpus via Skia renderer tests).
- [x] Gate 1: lazy-pack load isolation (ASCII does not load CJK/emoji).
- [x] Gate 1: cell-metric lock + wcwidth/spacer invariants (covered by renderer metrics + existing glyph harness spacer test).
- [x] Gate 1: SGR fg/bg sanity (two-pass regression guard) - covered by existing Avalonia render tests.
- [x] Gate 2: box/block seam continuity (+1px bridge) and null/space/U+2800 zero-ink probes - covered by existing glyph harness tests (box drawing / null/space).
- [x] Gate 3 smoke: representative Thai/Cherokee/Mongolian/Hiragana/Katakana/Hangul/CJK/emoji codepoints resolve to bundled fallback packs (deterministic Skia test). Full ink-cropped perceptual diff / Arabic-Hebrew shaping smoke remains a follow-up harness run.
- [~] 1215 harness integration extended by tests (CJK spacer invariant updated for resolved wide glyph) and representative pack-resolution smoke; full fixture-matrix/report extension for all new packs remains follow-up.
- [ ] Run `dotnet build XtermSharp.Net.sln -c Release` and `dotnet test XtermSharp.Net.sln -c Release`.

## Final
- [ ] Update docs with actual outcomes/verification notes.
- [ ] Confirm scope stayed limited to 1219 universal-font work only.
- [ ] Create version tag `v0.2.10` on the last task commit after final verification is green (per repo discipline).
