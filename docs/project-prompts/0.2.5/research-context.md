# 0.2.5 Research context - Linux glyph/reflow determinism

## Problem

CsSshClient.net Linux test parity (work item `20261213-1206`) found a deferred Linux-only glyph/buffer drift:
- Test: `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` (CsSshClient.Desktop.Tests, Avalonia headless + Skia).
- Symptom on Debian Linux rig (`pwshdotnet@192.168.0.12`): rendered/buffer text ended as `... PREEMPn` instead of the full expected Debian banner text.
- Status before this version: test skipped with `[AvaloniaFact(Skip=...)]`; root cause not fixed.

The failure may cross boundaries:
- XtermSharp.Net engine: buffer/resize/reflow/wrap/right-margin behavior.
- XtermSharp.Net.Avalonia control: arrange/resize timing, font metrics/cell sizing, render passes.
- CsSshClient.Desktop.Tests harness: host-dependent banner text, font fallback, frame capture timing.

## Evidence / source

- Work item (parity/acceptance): `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/`
- Work item (diagnostic/comparison tooling): `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/`
- Research question: `research/qA-a-glyph-buffer-drift-terminal-text-correctness.md` (index) / `research-question-qA-glyph-buffer-drift.md` (this folder)
- Research answer: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/research/qA-answer.md` (full) / `research-question-qA-glyph-buffer-drift-answer.md` (summary)

## Working hypothesis (from qA answer)

Most likely buffer/column divergence caused by Linux font fallback (wider DejaVu Sans Mono/Liberation Mono) shrinking `Cols` for a fixed pixel width, combined with right-margin overwrite / resize clamp / mid-feed arrange race. This produces the `... PREEMPn` signature (last column overwritten by final banner chars). Render-only AA differences are secondary.

## Validation target

- Deterministic engine/control behavior on Windows and Linux.
- Test no longer depends on host banner or system font.
- Buffer/cell assertions prove text correctness before pixel assertions.
