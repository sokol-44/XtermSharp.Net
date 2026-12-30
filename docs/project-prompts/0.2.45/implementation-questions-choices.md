# 0.2.45 implementation questions / choices

## Source

- Source work item: user-confirmed `0.2.45` WinForms test parity plan (2026-12-30).
- Scope rule: **this source work item is the only scope of this version (no unrelated fixes/features).**

## Q1. Version and scope

**Context:** 0.2.44 shipped the WinForms frontend with only 55 helper tests, while Avalonia has 122 tests across broader control/render/bridge/selection coverage. The user requested a new version adding WinForms tests matching Avalonia scope as far as practical plus glyph rendering tests.

**Options:**
- [x] A. `0.2.45` — test parity and glyph rendering tests only; no product behavior changes except a minimal internal test seam.
- [ ] B. Bundle unrelated WinForms features/fixes in the same version.
- [ ] C. Only add glyph tests and ignore control/bridge/selection parity.

**Recommendation:** A.
**Impact:** A closes the requested test gap with low product risk and keeps release scope clear.
Comment/Reason: **Decided (2026-12-30, user confirmed):** version `0.2.45`, XtermSharp.Net only.

## Q2. Bridge/selection test duplication

**Context:** `TerminalBridge` moved to core `XtermSharp.Net.Bridge` in 0.2.44, and `SelectionService` is engine-level. Avalonia tests already cover them, but WinForms suite has no local coverage.

**Options:**
- [x] A. Duplicate bridge/search and selection tests into `tests/XtermSharp.Net.WinForms.Tests` for suite-local parity coverage.
- [ ] B. Rely only on Avalonia/core tests and skip duplicating them.
- [ ] C. Extract a shared test library project.

**Recommendation:** A.
**Impact:** A gives WinForms suite self-contained coverage without production/refactor risk.
Comment/Reason: **Decided (2026-12-30, user confirmed):** duplicate bridge/selection tests.

## Q3. Glyph test file naming and placement

**Context:** Avalonia has `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs`. WinForms needs an equivalent glyph pixel test file; file names in separate projects can be identical, but explicit symmetric names make parity obvious.

**Options:**
- [x] A. Rename Avalonia file to `GlyphRenderTests.Avalonia.cs` and add `GlyphRenderTests.WinForms.cs` in the WinForms test project.
- [ ] B. Keep Avalonia `GlyphRenderTests.cs` and add `GlyphRenderTests.cs` in WinForms project (relying on separate namespaces/projects).
- [ ] C. Put WinForms glyph tests into a differently named class/file.

**Recommendation:** A.
**Impact:** A makes cross-project parity discoverable; only a file rename is needed on Avalonia side with no test assertion change.
Comment/Reason: **Decided (2026-12-30, user suggested and accepted plan option):** symmetric `.Avalonia.cs` / `.WinForms.cs` file names; class name stays `GlyphRenderTests` in each namespace.

## Q4. Internal render seam for WinForms glyph tests

**Context:** Avalonia glyph tests capture headless window frames. WinForms control paint is protected (`OnPaintSurface`) and needs a real HWND; duplicating the snapshot/palette construction in tests would drift from production.

**Options:**
- [x] A. Add a minimal `internal` test seam on WinForms `TerminalControl` that renders a frame to `SKBitmap`/`SKCanvas` using the real paint snapshot/palette/renderer path; guard by existing `InternalsVisibleTo`.
- [ ] B. Duplicate snapshot/palette logic in tests.
- [ ] C. Make a new public render/capture API.

**Recommendation:** A.
**Impact:** A tests the real control render path without public API surface or behavior change; B risks drift; C expands public API unnecessarily.
Comment/Reason: **Decided (2026-12-30, user confirmed):** yes to minimal internal render seam.

## Q5. STA/clipboard test stability

**Context:** WinForms clipboard and control handle behavior require STA/message-loop context; Windows clipboard can be transiently locked/flaky in CI. Avalonia tests use headless clipboard.

**Options:**
- [x] A. Add a dedicated STA test runner (`WinFormsTestHelper`) with exception propagation; isolate clipboard tests with retry/open-clipboard stability handling and no leaked state.
- [ ] B. Run tests directly on xUnit threadpool without STA assumptions and skip clipboard assertions.
- [ ] C. Use global clipboard state without retries (flaky risk).

**Recommendation:** A.
**Impact:** A provides reliable Windows-only control/clipboard coverage while minimizing CI flakiness.
Comment/Reason: **Decided (2026-12-30, user agreed):** isolate STA/clipboard tests with retries/stability handling.

## Q6. CI/release gating and Linux rig verification

**Context:** Existing workflows run `dotnet test XtermSharp.Net.slnx ... -f net10.0`, which skips the `net10.0-windows10.0.19041.0` WinForms test project even on Windows. Release workflow packs on `ubuntu-latest`. The workspace has a Linux rig available, but WinForms runtime tests cannot execute on Linux.

**Options:**
- [x] A. Run cross-platform verification on the Linux rig where possible (Release build with `EnableWindowsTargeting`, non-WinForms tests, format, lint); add explicit Windows WinForms test steps in `ci.yml`, and a Windows WinForms test job gating `pack`/`publish` in `release.yml`; document that WinForms runtime tests are Windows-only.
- [ ] B. Change the WinForms test project TFM/condition to make `-f net10.0` include it (would still fail on Linux).
- [ ] C. Do not gate WinForms tests in CI/release; rely only on local Windows runs.

**Recommendation:** A.
**Impact:** A ensures WinForms tests actually run on Windows CI/release without breaking Linux pack/publish or cross-platform test matrix.
Comment/Reason: **Decided (2026-12-30, user confirmed):** Linux rig available; test there if possible, with explicit Windows-only limitation for WinForms runtime tests.
