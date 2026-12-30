# 0.2.45 todo - WinForms test parity and glyph rendering

## Source

- Source work item: user-confirmed `0.2.45` WinForms test parity plan (2026-12-30); baseline tag `v0.2.44` (`f20181c`).
- **This source work item is the only scope of this version (no unrelated fixes/features).**

## Phase 0 - Planning

- [x] T1: Create self-contained `0.2.45` version documentation (`0.2.45-winforms-test-parity-glyph-rendering.md`, `0.2.45/plan.md`, `0.2.45/todo.md`, `0.2.45/implementation-questions-choices.md`).

## Phase 1 - Harness and internal seam

- [x] T2: Add WinForms test harness (`WinFormsTestHelper` STA runner/control factory) and duplicate `FakeTransport` into `tests/XtermSharp.Net.WinForms.Tests`.
- [x] T3: Add minimal `internal` render/test seam on WinForms `TerminalControl` reusing the real snapshot/palette/render path (no public API change); verify existing tests/build.

## Phase 2 - Duplicate UI-agnostic coverage and helper parity

- [x] T4: Duplicate `TerminalBridgeTests` and `TerminalBridgeSearchTests` into WinForms test project (namespace/project-reference adjusted; behavior assertions preserved).
- [x] T5: Duplicate `SelectionTests` into WinForms test project (engine-level coverage).
- [x] T6: Extend `WinFormsKeyMapperTests` / `ImeResultParserTests` for any missing parity gaps versus Avalonia helper tests.

## Phase 3 - WinForms control tests

- [x] T7: Add control resize/font/DPI tests (first real size not default 80x24, grid resize to fit, same-size dedupe, degenerate size no notify, transport resize notification, `ResolvedFontDescription`/fallback, `RefreshDpiMetrics`).
- [x] T8: Add key/char/focus/dirty smoke tests (mapped keys, char/control filtering, AltGr safety, clipboard shortcut interception, focus reports, timer/invalidate smoke).
- [x] T9: Add clipboard/paste/copy/select-all and mouse tests (bracketed paste, CR/LF normalization, empty clipboard, large payload, copy no selection, select-all; wheel scrollback/reporting, drag selection, selection auto-copy, right-click paste when selection exists) using STA stability helper.

## Phase 4 - Glyph and render tests

- [x] T10: Rename `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs` to `GlyphRenderTests.Avalonia.cs` (file rename only; class/namespace/assertions unchanged).
- [x] T11: Add `tests/XtermSharp.Net.WinForms.Tests/GlyphRenderTests.WinForms.cs` with real Skia glyph pixel assertions via internal seam (sample text/ink, repeated glyphs/no tofu, wide glyph cell advance, underline no-leak, space no ink, full block dense ink; capture optional PNG under `artifacts/test-captures` if useful).
- [x] T12: Add portable color/resize render parity tests for WinForms where feasible (OSC 11 background override, OSC 4 palette repaint, SGR 256 background/ramp, narrow resize clears stale pixels) or document any omitted Avalonia-specific fixture/harness cases.

## Phase 5 - CI/release and Linux rig

- [x] T13: Update `.github/workflows/ci.yml` to run WinForms tests explicitly on Windows and `.github/workflows/release.yml` to gate pack/publish on a Windows WinForms test job (preserve existing 5-package verification and Linux pack flow).
- [x] T14: Run available Linux rig verification (Release build including WinForms target via `EnableWindowsTargeting`, cross-platform `-f net10.0` tests, format/lint where available) and record results plus explicit Windows-only WinForms test limitation.

## Phase 6 - Docs, verification, release

- [x] T15: Update `CHANGELOG.md`/docs as needed for 0.2.45 test coverage and workflow changes; record verification outcomes in Notes.
- [x] T16: Run full Windows verification (`build`, `test`, explicit WinForms test project, `format`, `dev.ps1 lint/build/test`), fix failures and rerun until green.
- [x] T17: Confirm final scope compliance (only this work item) and create lightweight tag `v0.2.45` on the last task commit after final verification is green (unless user explicitly directed otherwise).

## Notes / follow-ups

- WinForms tests execute on Windows only; Linux rig validates cross-platform build/tests/formatting only.
- Existing QA/CI test filter `-f net10.0` skips the Windows-only WinForms TFM by design; explicit Windows steps are required.
- Glyph tests must remain tolerant of platform font metrics (cell-relative ink assertions, not byte-exact PNG equality).
- No public API or product behavior changes except the minimal internal render seam.
- T14 Linux rig (`pwshdotnet@192.168.0.12`, Debian, .NET SDK 10.0.404) from bundle clone of `582c7c0`:
  - `dotnet build XtermSharp.Net.slnx -c Release`: success, 0 warnings/0 errors (WinForms project/test compiled via `EnableWindowsTargeting`).
  - `dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0`: core 162 passed, Skia 16 passed, Avalonia 122 passed; WinForms test project skipped by design (Windows-only TFM/runtime).
  - `dotnet format --verify-no-changes --no-restore`: exit 0.
  - `pwsh -NoProfile -File tools/dev.ps1 lint`: VERDICT PASS, exit 0.
  - Explicit limitation: WinForms runtime tests cannot execute on Linux; they were verified separately on Windows.
- T16 Windows verification (2026-12-30, after hardening clipboard helper retries):
  - `dotnet build XtermSharp.Net.slnx -c Debug`: success, 0 warnings / 0 errors.
  - `dotnet test XtermSharp.Net.slnx --no-build -c Debug`: all pass - core 162 (net8.0) + 162 (net10.0), Skia 16 (net8.0) + 16 (net10.0), Avalonia 122 (net8.0) + 122 (net10.0), WinForms 131 (net10.0-windows).
  - `dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj --no-build -c Debug`: 131 passed, 0 failed. Repeated WinForms full runs: 12/12 clean after helper retry/readback hardening.
  - `dotnet format XtermSharp.Net.slnx --verify-no-changes --severity warn`: exit 0.
  - `pwsh -NoProfile -File tools/dev.ps1 lint`: VERDICT PASS, exit 0.
  - `pwsh -NoProfile -File tools/dev.ps1 build`: VERDICT PASS, exit 0.
  - `pwsh -NoProfile -File tools/dev.ps1 test`: VERDICT PASS, exit 0 (all suites including WinForms 131 passed).
- T17 scope confirmation: diff from `v0.2.44` (`f20181c`) to final task commit contains only 0.2.45 docs, WinForms test additions/duplication, Avalonia glyph test rename, minimal internal WinForms `TerminalControl` render/test seam, core `InternalsVisibleTo`, CI/release WinForms gates, CHANGELOG/README updates. No unrelated product/behavior changes.
