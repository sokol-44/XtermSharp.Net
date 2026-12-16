# Research answer (qA) - Glyph buffer drift / terminal text correctness

Source (full): `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/research/qA-answer.md`.
Status: research answered; implementation/validation pending.

## Decision summary (actionable)

1. **Treat as buffer/column divergence first, not Skia AA.** Primary hypothesis: Linux Fontconfig fallback resolves a wider monospace font (e.g. DejaVu Sans Mono/Liberation Mono) than Windows, reducing `Cols` for the same pixel width. If auto-wrap/resize clamping/right-margin overwrite happens during banner feed, trailing chars overwrite the last column, yielding `... PREEMPn`.
2. **Make tests deterministic.** Bundle SIL OFL monospace `.ttf` as `avares://` in test project; use seeded UTF-8 byte fixtures (no live `uname`/MOTD/banner); pin grid (`Cols/Rows`) and confirm `ArrangeOverride`/cols before asserting text.
3. **Separate layers.** Assert engine buffer/cells first (`Code`, `Width`, `Attribute`, cursor, row text) before Avalonia/Skia frame capture. Use `XtermEscapeSequenceRunner -Strict` for parser/reflow isolation where applicable.
4. **Capture diagnostics on mismatch.** Emit structured row/cell hex dump: cols/rows/YBase/ViewportY/cursor, input hex, per-row wrapped/trimmed text, per-cell `U+XXXX`/glyph/width/attr. Fail messages must contain enough data for rig diagnosis.
5. **Render assertions must be structural.** Pump dispatcher/frame ticks (`Dispatcher.UIThread.RunJobs()` + `AvaloniaHeadlessPlatform.ForceRenderTimerTick()`), then assert non-zero ink pixel count / luminance delta; do not compare raw cross-OS PNG hashes.
6. **Snapshot policy.** Prefer buffer invariants + `SKFont.GetGlyph(cp) != 0` checks + ink-threshold bounds. Per-OS baselines only for small targeted fixtures (Verify.ImageSharp) if needed.

## Debug plan (minimal)

- Reproduce on Debian rig with diagnostics enabled; dump buffer state before capture.
- Verify actual resolved font and cell width/cols on Linux.
- Feed deterministic banner bytes synchronously to engine; check if buffer already ends `... PREEMPn`.
- If buffer wrong: fix reflow/resize/right-margin clamp/wrap invariant in engine/control path.
- If buffer right but pixels wrong: fix render pass (null-cell/width==0 skip, bounds clear, font fallback/glyph coverage) and keep test deterministic.
- Unskip CsSshClient deferred glyph test only after Windows + Linux rig pass.

## Risks / watch items

- DirectWrite vs FreeType subpixel differences break exact image hashes.
- DIP/point scaling confusion; keep explicit pixel/DIP assumptions.
- Bundled test font license must be permissive (SIL OFL) and included.
- Do not re-enable old host-banner/system-font-dependent test without deterministic fixture.
