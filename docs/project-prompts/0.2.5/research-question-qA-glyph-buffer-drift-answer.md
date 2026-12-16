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

## Session evidence (2026-12-16)

- Reproduced on Linux rig (`pwshdotnet@192.168.0.12`, Debian, XtermSharp `3920d67` temp copy): `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` failed.
- Diagnostics: `Cols=49 Rows=14 CursorX=15 CursorY=1 YBase=0`; row 0 ended with `PREEMPT`; row 1 started with `_DYNAMIC Debian`; full 64-char sample was present across wrapped rows.
- Conclusion: no buffer corruption/reflow overwrite observed. Root cause was test assumption (sample fits row 0 at fixed 640px) vs narrower Linux font metrics (49 cols).
- Fix applied in XtermSharp.Net: deterministic wrapped-row reconstruction + hex dump helper (`DumpRowHex`); added `GlyphCompare` and geometric ink invariants (`Space_RendersNoInkMask`, `FullBlock_RendersDenseInk`).
- Verification: targeted glyph test passes Windows net8.0/net10.0 and Linux rig net8.0/net10.0; full `XtermSharp.Net.slnx` build/tests pass on Windows (0 failures).
- Evidence: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/evidence/linux-rig/glyph-drift-2026-12-15.md`.
