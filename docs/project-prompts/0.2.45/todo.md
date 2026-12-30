# 0.2.45 todo - WinForms test parity and glyph rendering

## Source

- Source work item: user-confirmed `0.2.45` WinForms test parity plan (2026-12-30); baseline tag `v0.2.44` (`f20181c`).
- **This source work item is the only scope of this version (no unrelated fixes/features).**

## Phase 0 - Planning

- [x] T1: Create self-contained `0.2.45` version documentation (`0.2.45-winforms-test-parity-glyph-rendering.md`, `0.2.45/plan.md`, `0.2.45/todo.md`, `0.2.45/implementation-questions-choices.md`).

## Phase 1 - Harness and internal seam

- [ ] T2: Add WinForms test harness (`WinFormsTestHelper` STA runner/control factory) and duplicate `FakeTransport` into `tests/XtermSharp.Net.WinForms.Tests`.
- [ ] T3: Add minimal `internal` render/test seam on WinForms `TerminalControl` reusing the real snapshot/palette/render path (no public API change); verify existing tests/build.

## Phase 2 - Duplicate UI-agnostic coverage and helper parity

- [ ] T4: Duplicate `TerminalBridgeTests` and `TerminalBridgeSearchTests` into WinForms test project (namespace/project-reference adjusted; behavior assertions preserved).
- [ ] T5: Duplicate `SelectionTests` into WinForms test project (engine-level coverage).
- [ ] T6: Extend `WinFormsKeyMapperTests` / `ImeResultParserTests` for any missing parity gaps versus Avalonia helper tests.

## Phase 3 - WinForms control tests

- [ ] T7: Add control resize/font/DPI tests (first real size not default 80x24, grid resize to fit, same-size dedupe, degenerate size no notify, transport resize notification, `ResolvedFontDescription`/fallback, `RefreshDpiMetrics`).
- [ ] T8: Add key/char/focus/dirty smoke tests (mapped keys, char/control filtering, AltGr safety, clipboard shortcut interception, focus reports, timer/invalidate smoke).
- [ ] T9: Add clipboard/paste/copy/select-all and mouse tests (bracketed paste, CR/LF normalization, empty clipboard, large payload, copy no selection, select-all; wheel scrollback/reporting, drag selection, selection auto-copy, right-click paste when selection exists) using STA stability helper.

## Phase 4 - Glyph and render tests

- [ ] T10: Rename `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs` to `GlyphRenderTests.Avalonia.cs` (file rename only; class/namespace/assertions unchanged).
- [ ] T11: Add `tests/XtermSharp.Net.WinForms.Tests/GlyphRenderTests.WinForms.cs` with real Skia glyph pixel assertions via internal seam (sample text/ink, repeated glyphs/no tofu, wide glyph cell advance, underline no-leak, space no ink, full block dense ink; capture optional PNG under `artifacts/test-captures` if useful).
- [ ] T12: Add portable color/resize render parity tests for WinForms where feasible (OSC 11 background override, OSC 4 palette repaint, SGR 256 background/ramp, narrow resize clears stale pixels) or document any omitted Avalonia-specific fixture/harness cases.

## Phase 5 - CI/release and Linux rig

- [ ] T13: Update `.github/workflows/ci.yml` to run WinForms tests explicitly on Windows and `.github/workflows/release.yml` to gate pack/publish on a Windows WinForms test job (preserve existing 5-package verification and Linux pack flow).
- [ ] T14: Run available Linux rig verification (Release build including WinForms target via `EnableWindowsTargeting`, cross-platform `-f net10.0` tests, format/lint where available) and record results plus explicit Windows-only WinForms test limitation.

## Phase 6 - Docs, verification, release

- [ ] T15: Update `CHANGELOG.md`/docs as needed for 0.2.45 test coverage and workflow changes; record verification outcomes in Notes.
- [ ] T16: Run full Windows verification (`build`, `test`, explicit WinForms test project, `format`, `dev.ps1 lint/build/test`), fix failures and rerun until green.
- [ ] T17: Confirm final scope compliance (only this work item) and create lightweight tag `v0.2.45` on the last task commit after final verification is green (unless user explicitly directed otherwise).

## Notes / follow-ups

- WinForms tests execute on Windows only; Linux rig validates cross-platform build/tests/formatting only.
- Existing QA/CI test filter `-f net10.0` skips the Windows-only WinForms TFM by design; explicit Windows steps are required.
- Glyph tests must remain tolerant of platform font metrics (cell-relative ink assertions, not byte-exact PNG equality).
- No public API or product behavior changes except the minimal internal render seam.
