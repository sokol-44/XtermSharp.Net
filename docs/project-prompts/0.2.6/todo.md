# TODO - 0.2.6 Glyph test capture metrics fix (CI)

Source: user-reported GitHub Actions CI failure for `GlyphRenderTests.Space_RendersNoInkMask` (0.2.5). Only scope of this version: this CI failure. No unrelated fixes/features.

- [x] Reproduce the reported failure locally.
- [x] Isolate root cause (cell-metric overshoot in `CaptureText` bleeds into cursor pixel).
- [x] Fix `CaptureText` cell-metric calculation (`Floor` to match rendered cell size).
- [x] Verify `Space_RendersNoInkMask` passes on net8.0 and net10.0.
- [x] Record version docs (`plan.md`, top-level prompt/spec).
- [ ] Run broader Avalonia/core test suites as confidence check (optional, before tag).
- [ ] Tag `v0.2.6` when validated on CI.
