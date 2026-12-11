# 0.2.2 - Visual reflow/erase regressions (XtermSharp.Net)

## Overview
Fix and lock regressions evidenced by `docs/work-items/20260610-2041-visual-reflow-erase/evidence/` (PuTTY baselines): engine width-decrease reflow corruption/stray cleared-cell artifacts (#2), engine history/edit erase corruption (#3), and XtermSharp.Net.Avalonia initial-size resize notification contract (#1 control side). Work is test-first where feasible; fixes are limited to proven behavior.

Source of truth: `../../../../docs/work-items/20260610-2041-visual-reflow-erase/plan.md`.
Prompt/spec: `../0.2.2-visual-reflow-erase-regressions.md`.

## Scope
- In scope (this repo): `XtermSharp.Net` engine tests/fixes; `XtermSharp.Net.Avalonia` headless/control tests/fixes for render artifact and initial-resize contract; deterministic fixtures derived from visual-errors scripts.
- Out of scope: CsSshClient.Desktop PTY attach/startup ordering (tracked in CsSshClient.net, issue #1 integration), full Desktop visual-golden harness (0.1.14), unrelated terminal features.

## Architecture / risk notes
- Reflow is behavior-sensitive (scrollback, wrapped-line flags, cursor). Add failing fixtures before refactor; `ReflowNarrower` is primary #2 suspect.
- Stray `°` artifacts may originate in engine clear semantics or Avalonia renderer wide-cell clear; reproduce at both layers.
- #3 may mix engine erase semantics and Desktop key mapping; isolate with engine sequence/buffer tests first.
- PuTTY baseline is not universally "correct" (Arabic shaping/BiDi, Thai combining); do not encode known PuTTY defects as expected.

## Task List

### Phase 1: Engine reflow regressions (#2)
- [ ] Task 1: Add failing reflow regression tests (`ReflowTests` / fixtures) for width-decrease orphan stubs, round-trip rejoin, CJK/wide-char integrity, and cleared-tail/no-stray-cell invariants using cases derived from `lorem_ipsum_test.sh` (80/145/153/178 cols).
- [ ] Task 2: Fix `ReflowNarrower`/`ReflowWider`/`Buffer.Resize`/`BufferLine` clear+wrap semantics until Task 1 passes; keep cursor/scrollback behavior covered.

### Checkpoint: Phase 1
- [ ] Repro tests for #2 pass in Debug/Release for `XtermSharp.Net.Tests`; no existing engine regressions.

### Phase 2: Engine erase/edit regressions (#3)
- [ ] Task 3: Add failing sequence/buffer tests for PSReadLine/readline-style rewrites: `CUU/CUD` recall + `EL/CHA/CUB/ECH/ED` and Backspace edge cases (stale tail after Down, repeated BS tail corruption).
- [ ] Task 4: Fix `InputHandler` CSI erase/cursor handling and/or `Terminal.Backspace` as proven by Task 3; keep behavior narrow and test-backed.

### Checkpoint: Phase 2
- [ ] Repro tests for #3 pass in Debug/Release for `XtermSharp.Net.Tests`; no existing engine regressions.

### Phase 3: Avalonia control/render regressions (#1 control side, #2 render artifact)
- [ ] Task 5: Add/extend Avalonia headless tests for 256-color baseline mapping and post-shrink clear/no-stray-remnant rendering (pixel/buffer as appropriate).
- [ ] Task 6: Add/extend control/bridge tests proving initial real-size resize notification on first arrange/attach (not 80x24 default) and no same-size resize storm.
- [ ] Task 7: Fix Avalonia control/bridge/render issues only if Tasks 5-6 expose them.

### Checkpoint: Phase 3
- [ ] Avalonia tests pass in Debug/Release; initial-size contract and render no-remnant case covered.

### Phase 4: Corpus/verification cleanup
- [ ] Task 8: Add minimal deterministic fixtures/manifest entries derived from visual-errors scripts (text/escape fixtures; Windows-only pixel baselines only where required) with known-issue IDs.
- [ ] Task 9: Run full touched test suites (`XtermSharp.Net.Tests`, `XtermSharp.Net.Avalonia.Tests`) in Debug and Release; record results/remaining risks.

### Checkpoint: Phase 4 (Complete)
- [ ] All acceptance criteria in prompt met or remaining gaps explicitly documented.

## Verification commands (run from `XtermSharp.Net/`)
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release`
- `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug`
- `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Release`

## Dependencies / handoff
- CsSshClient.net issue #1 integration (actual PTY resize on tab attach/startup via `SshTerminalTransportAdapter`/VM) requires Desktop-side change; coordinate after/alongside Task 6 contract.
- Desktop visual golden harness remains CsSshClient.net 0.1.14 scope; this plan supplies engine/control regressions and fixtures.

## Outcomes (2026-06-10)

### Completed (XtermSharp.Net / XtermSharp.Net.Avalonia)
- **#2 engine reflow (fixed):** ReflowNarrower/ReflowWider/Buffer.Resize corrected for narrow rejoin, cursor remap, wrapped-line length/trim underflow, and full stale-tail clearing. Added ReflowTests covering narrow rejoin, narrow->wide->narrow round-trip (ASCII/PL/Cyrillic/CJK text), cleared-tail invariant, cursor-on-wrapped-line + scrollback edge, CJK wide-char no-split, and capture-like size steps 80x24 <-> 145x43/153x43 and 178x54 v3 case.
- **#2/#3 deferred-wrap safety (fixed):** InputHandler.Print clamps stale pending-wrap (allows only legitimate DECAWM right-edge pending wrap); Buffer.ClampPendingWrap() normalizes pending wrap before cursor/erase/edit ops (Index/ReverseIndex, CUU/CUD/CUF/CUB/CBT/HT, ED/EL). Prevented regression on t0006-IND/t0056-ED.
- **#3 erase/edit coverage:** EraseEditingTests covers BS left/no-erase, BS at col 0, shell BS SP BS erase pattern, EL0/EL1, CHA+EL redraw, CUU/CUD+CHA+EL redraw, ECH. No engine Backspace semantic change required by reproduced cases.
- **#1 Avalonia initial-resize contract (fixed, control side):** TerminalControl ignores degenerate 0x0/sub-cell arrange passes, resets reported size on attach/detach, invalidates arrange on attach and font-metric changes, and MeasureOverride no longer biases layout to 80x24. TerminalControlTests added for degenerate arrange and first real arrange reporting actual size.
- **#2 render-side guard (minimal):** renderer defensively treats out-of-range line cells as default to avoid last-cell smear; full-bounds clear/two-pass order retained. ResizeRenderTests added for 256-color SGR background (48;5;196), greyscale ramp (232/255), and narrow-resize gutter/background no-stale-pixel assertion. Engine box-drawing/CJK smoke added (ReflowTests.Resize_BoxDrawingAndCjk_Smoke_NoCorruption).
- **Fixtures:** 	ests/XtermSharp.Net.Tests/Fixtures/VisualCorpus/ (manifest + text/escape fixtures derived from docs/work-items/20260610-2041-visual-reflow-erase/evidence/*).

### Verification (from XtermSharp.Net/)
- dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug -f net10.0 => 96 passed, 0 failed.
- dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release -f net10.0 => 96 passed, 0 failed.
- dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug -f net10.0 => 99 passed, 1 skipped, 0 failed.
- dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Release -f net10.0 => 96 passed, 1 skipped, 0 failed (pre-latest-test-add run; no Avalonia code changed after).

### Remaining risks / not in this repo
- **#1 end-to-end (CsSshClient.net handoff):** Desktop/session host must send PTY window-change on SSH connect/attach/re-attach using the real control grid size (not 80x24) once known. Handle "PTY ready before first arrange" and "arrange before PTY ready" by resending on first real resize. TerminalBridge.NotifyViewportResized already forwards real grid changes to transport; no public generation/viewport API was added.
- **#2 visual confirmation:** engine reflow and render guards are covered by deterministic tests, but no pixel-golden corpus/harness exists in this repo. Full visual confirmation remains in CsSshClient.net 0.1.14 (Windows-first golden harness).
- **#3 PSReadLine exact bytes:** tests cover common EL/CHA/ECH/CUU/CUD/BS-space-BS patterns; if a real PSReadLine/readline byte sequence still reproduces, capture bytes and add a focused sequence test.
- **PuTTY parity caveat:** do not encode known PuTTY defects as expected (Arabic shaping/BiDi, Thai combining).