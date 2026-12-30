# 0.2.45 plan - WinForms test parity and glyph rendering

## Overview

Expand the `XtermSharp.Net.WinForms` test suite to cover the practical scope of the Avalonia frontend tests, including bridge/selection test parity, WinForms control behavior, and real Skia glyph rendering pixel assertions. Add an explicit Windows WinForms test gate to CI/release while keeping the existing Linux pack/publish flow.

## Source

- Source work item: user-confirmed `0.2.45` WinForms test parity plan (2026-12-30).
- Baseline: tag `v0.2.44` (`f20181c`), including the WinForms package, sample, 55 helper tests, and release workflow package verification fix.
- Affected repo: `XtermSharp.Net` only.
- Self-contained docs: `docs/project-prompts/0.2.45/` and `docs/project-prompts/0.2.45-winforms-test-parity-glyph-rendering.md`.

## Scope (this version only)

**This source work item is the only scope of this version (no unrelated fixes/features).**

In scope:

- Duplicate `TerminalBridgeTests`, `TerminalBridgeSearchTests`, and `SelectionTests` into `tests/XtermSharp.Net.WinForms.Tests`.
- Add WinForms control tests matching practical Avalonia coverage (resize, font/DPI, clipboard, key/char routing, mouse wheel/selection, focus/dirty smoke, bridge search with control attached).
- Add a WinForms STA/message-loop test harness and clipboard test stability helper.
- Add a minimal internal render/test seam on WinForms `TerminalControl` and add glyph rendering tests using real Skia pixels.
- Rename `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs` to `GlyphRenderTests.Avalonia.cs` and add `tests/XtermSharp.Net.WinForms.Tests/GlyphRenderTests.WinForms.cs`.
- Add Windows WinForms test steps/jobs to `.github/workflows/ci.yml` and `.github/workflows/release.yml`.
- Run available verification on the Linux rig for cross-platform checks and record explicit limitations.

Out of scope:

- Product behavior/feature changes, public API additions, new NuGet packages.
- Avalonia test assertion changes beyond the glyph test file rename.
- SSH/PTY/mRemoteNG/CsSshClient integration changes.
- GPU `SKGLControl`, IME preedit overlay, or other unrelated WinForms feature work.
- Altering the existing `-f net10.0` cross-platform solution test semantics.

## Architecture / design notes

- **Existing test baseline:** `tests/XtermSharp.Net.WinForms.Tests` currently contains only `WinFormsKeyMapperTests` and `ImeResultParserTests` (55 cases). `tests/XtermSharp.Net.Avalonia.Tests` contains the broader suite (bridge, search, selection, control, color/resize, glyph render/harness/fixture tests).
- **Shared bridge/selection:** `TerminalBridge` is now in core `XtermSharp.Net.Bridge`; duplicate bridge/search/selection tests into the WinForms test project with only namespace/project-reference adjustments. This gives WinForms-suite-local parity coverage without changing production code.
- **Control test harness:** add a small STA test runner (dedicated STA thread with exception propagation) and control factory that creates a real `TerminalControl` with handle on a hidden/offscreen form when needed. Use `FakeTransport` (duplicated from Avalonia tests) for transport assertions.
- **Clipboard stability:** isolate clipboard tests in the STA runner; use retry/open-clipboard stability handling and ensure clipboard state does not leak across cases. Keep clipboard tests Windows-only (already project TFM).
- **Internal render seam:** add a minimal `internal` method/helper on `TerminalControl` (guarded by existing `InternalsVisibleTo XtermSharp.Net.WinForms.Tests`) that renders a frame to an `SKBitmap`/`SKCanvas` using the same snapshot/palette/renderer path as `OnPaintSurface`. No public API change; avoid duplicating snapshot logic in tests.
- **Glyph rendering tests:** use the WinForms renderer path with the existing universal/default font configuration (same as control) to assert real pixels. Mirror portable Avalonia glyph invariants rather than relying on Avalonia headless window capture. Optional top-repo/gitignored fixture tests remain skip-safe or are omitted in WinForms initially; document any omitted fixture-dependent cases.
- **File naming:** rename Avalonia file to `GlyphRenderTests.Avalonia.cs` and add `GlyphRenderTests.WinForms.cs`; keep class name `GlyphRenderTests` in each project's own namespace.
- **CI/release:** existing `dotnet test XtermSharp.Net.slnx ... -f net10.0` skips a `net10.0-windows10.0.19041.0` project. Add explicit Windows-only WinForms test invocation in CI and a Windows release test job gating `pack`/`publish`.

## Risks / decision notes

- **STA/clipboard flakiness:** Windows clipboard can be locked by other processes; use retries/timeouts and keep tests isolated. (Q5)
- **WinForms CI runtime:** WinForms tests cannot execute on Linux; Linux rig validates build/cross-platform suites only. (Q6)
- **Render seam scope:** internal seam must not change `TerminalControl` behavior; verify existing tests plus release build. (Q4)
- **Glyph font metrics:** assertions must be tolerant of platform font metric differences like Avalonia glyph tests (ink thresholds/cell-relative checks, not brittle byte-for-byte PNG equality).
- **Avalonia rename risk:** file rename only; keep namespace/class/assertions unchanged and update any references (e.g. docs/project task references if needed).

## Phased tasks / checkpoints

### Phase 0 - Planning
- Create self-contained `0.2.45` version docs and decision log (T1).

### Phase 1 - Harness and seam
- Add WinForms test harness (`WinFormsTestHelper` STA runner/control factory, `FakeTransport`) and internal render seam on `TerminalControl` (T2-T3).

### Phase 2 - Duplicate UI-agnostic coverage and extend helpers
- Duplicate bridge/search/selection tests into WinForms test project (T4-T5).
- Extend WinForms key mapper / IME helper tests only for parity gaps (T6).

### Phase 3 - WinForms control tests
- Add resize/DPI/font tests (T7).
- Add key/char/focus/dirty smoke tests (T8).
- Add clipboard/paste/copy/select-all and mouse wheel/selection/right-click tests using STA harness (T9).

### Phase 4 - Glyph rendering tests
- Rename Avalonia `GlyphRenderTests.cs` -> `GlyphRenderTests.Avalonia.cs` (T10).
- Add WinForms `GlyphRenderTests.WinForms.cs` with real Skia glyph pixel assertions via internal seam (T11).
- Add portable color/resize render parity tests where feasible (T12).

### Phase 5 - CI/release and Linux rig
- Add Windows WinForms test step to `ci.yml` and Windows WinForms test job to `release.yml` (T13).
- Run Linux rig cross-platform verification and record explicit Windows-only limitation (T14).

### Phase 6 - Docs, verification, release
- Update `CHANGELOG.md`/docs as needed and record verification outcomes (T15).
- Run full Windows verification (build/test/format/dev lint/build/test), fix and rerun until green (T16).
- Confirm final scope compliance and create lightweight tag `v0.2.45` on last task commit (T17).

## Verification commands

Run from `XtermSharp.Net/` on Windows:

```powershell
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test XtermSharp.Net.slnx --no-build -c Debug
dotnet test tests\XtermSharp.Net.WinForms.Tests\XtermSharp.Net.WinForms.Tests.csproj --no-build -c Debug
dotnet format XtermSharp.Net.slnx --verify-no-changes --severity warn
pwsh -NoProfile -File tools/dev.ps1 lint
pwsh -NoProfile -File tools/dev.ps1 build
pwsh -NoProfile -File tools/dev.ps1 test
```

Linux rig where possible:

```bash
dotnet build XtermSharp.Net.slnx -c Release
dotnet test XtermSharp.Net.slnx --no-build -c Release -f net10.0
dotnet format XtermSharp.Net.slnx --verify-no-changes --severity warn
```

Explicit note: WinForms tests target `net10.0-windows10.0.19041.0` and require Windows runtime; do not treat skipped WinForms runtime execution on Linux as a failure of implementation, but record it.

## Dependencies / handoff notes

- Depends on existing `XtermSharp.Net.WinForms` control (from 0.2.44) and `XtermSharp.Net.Bridge` shared core.
- No new NuGet dependencies expected.
- Existing tests/fixtures in `tests/XtermSharp.Net.Avalonia.Tests` can be referenced as behavior templates; copy only portable test code/helpers needed.
- Keep Windows test runs and Linux rig runs separate; record both outcomes in `todo.md` Notes.

## Outcome / source references

- Top-level spec: `docs/project-prompts/0.2.45-winforms-test-parity-glyph-rendering.md`
- Decision log: `docs/project-prompts/0.2.45/implementation-questions-choices.md`
- Local references: `tests/XtermSharp.Net.Avalonia.Tests/` (scope reference), `tests/XtermSharp.Net.WinForms.Tests/` (target), `src/XtermSharp.Net.WinForms/Controls/TerminalControl.cs`, `.github/workflows/ci.yml`, `.github/workflows/release.yml`.
