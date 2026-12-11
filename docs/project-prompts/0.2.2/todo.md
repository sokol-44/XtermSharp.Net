# 0.2.2 TODO - Visual reflow/erase regressions

Source plan: `plan.md`
Spec: `../0.2.2-visual-reflow-erase-regressions.md`
Master evidence/plan: `../../../../docs/work-items/20260610-2041-visual-reflow-erase/plan.md`

## Phase 1 - Engine reflow (#2)
- [x] Add `ReflowTests` (or equivalent) for width decrease re-join: no orphan stub rows/fragments (`15 5` / split words / split CJK tails) after shrink.
- [x] Add round-trip test (narrow->wide->narrow) preserving logical lines for ASCII, Polish diacritics, Cyrillic, CJK from `lorem_ipsum_test.sh`.
- [x] Add cleared-tail invariant test: cells cleared by reflow/resize become default/null (no stray `°`/ring remnants in buffer).
- [x] Add cursor-on-wrapped-line + scrollback-edge resize cases.
- [x] Add deterministic size-step cases mirroring captures (80x24 <-> 145x43, 153x43 narrow/wide, 178-col v3 case). (`ReflowTests.Resize_CaptureSizeSteps_80x24_145x43_153x43_PreserveLogicalText`, `Resize_CaptureSizeStep_178x54_V3_PreservesMixedScriptLine`)
- [x] Fix `ReflowNarrower`/`ReflowWider`/`Buffer.Resize`/`BufferLine` wrap+clear semantics (minimal, test-proven).

## Phase 2 - Engine erase/edit (#3)
- [x] Add sequence test: history recall (`CUU`) then `CUD`/Down rewrite leaves no stale tail (EL/CHA/CUB/ECH behavior). (CHA+EL and CUU/CUD+CHA+EL redraw cases covered)
- [x] Add sequence test: repeated Backspace does not leave duplicated tail (`.sh.sh` symptom). (BS-only + shell BS-space-BS erase pattern covered; no engine-side duplication found)
- [x] Add edge-case tests: Backspace at column 0/left margin; EL(0/1/2), CHA, CUB, CUF, ECH, ED interactions used by PSReadLine/readline rewrites. (core covered; extend if reproduced)
- [x] Fix `InputHandler` / `Terminal.Backspace` only as required by failing tests. (deferred-wrap clamp/normalize; no Backspace semantic change needed)

## Phase 3 - Avalonia render/control (#1 control side, #2 artifact)
- [x] Add/extend 256-color render/buffer baseline test (38;5/48;5 cube + 232-255 greyscale ramp, cell alignment). (ResizeRenderTests SGR 256-color bg + greyscale pixel assertions)
- [x] Add/extend post-shrink clear/no-stray-remnant render test (targets ring/`°` artifact layer). (ResizeRenderTests narrow-resize gutter/background assertion; engine tail-clear covered by reflow tests)
- [x] Add/extend wide-CJK occupancy/box-drawing smoke assertions where deterministic. (`ReflowTests.Resize_BoxDrawingAndCjk_Smoke_NoCorruption`; Avalonia glyph-render tests remain as existing coverage)
- [x] Add/extend initial-resize test: first real arrange/attach emits measured cols/rows (not 80x24 default); same-size arrange no-op/no storm. (degenerate 0x0 guard + first-real-arrange tests; attach/detach reset in control)
- [x] Apply minimal Avalonia fix only if tests expose control/render defect. (degenerate arrange guard, MeasureOverride no longer biases to 80x24, attach/detach reset, defensive out-of-range cell render)

## Phase 4 - Corpus / verification
- [x] Add minimal deterministic fixtures derived from `visual-errors` scripts (text/escape fixtures; manifest metadata where useful). (`tests/XtermSharp.Net.Tests/Fixtures/VisualCorpus/*`, manifest maps to visual-errors sources/IDs).
- [x] Run `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`. (90 passed, 0 failed)
- [x] Run `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release`. (90 passed, 0 failed)
- [x] Run `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug`. (96 passed, 1 skipped, 0 failed)
- [x] Run `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Release`. (96 passed, 1 skipped, 0 failed)
- [x] Record outcomes/remaining risks in plan or handoff note; confirm no unrelated regressions. (see plan.md Outcomes/Handoff; Debug+Release engine/Avalonia tests green).

## Handoff / not in this repo
- [ ] CsSshClient.net: initial PTY resize on tab attach/startup + Desktop regression test (`SshTerminalTransportAdapter`/VM) - tracked outside XtermSharp.Net.
- [ ] CsSshClient.net 0.1.14: visual golden harness / PNG diff artifacts.
