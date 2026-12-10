# 0.2.2 TODO - Visual reflow/erase regressions

Source plan: `plan.md`
Spec: `../0.2.2-visual-reflow-erase-regressions.md`
Master evidence/plan: `../../../Temporary-todo/visual-errors/visual-errors-test-plan.md`

## Phase 1 - Engine reflow (#2)
- [ ] Add `ReflowTests` (or equivalent) for width decrease re-join: no orphan stub rows/fragments (`15 5` / split words / split CJK tails) after shrink.
- [ ] Add round-trip test (narrow->wide->narrow) preserving logical lines for ASCII, Polish diacritics, Cyrillic, CJK from `lorem_ipsum_test.sh`.
- [ ] Add cleared-tail invariant test: cells cleared by reflow/resize become default/null (no stray `°`/ring remnants in buffer).
- [ ] Add cursor-on-wrapped-line + scrollback-edge resize cases.
- [ ] Add deterministic size-step cases mirroring captures (80x24 <-> 145x43, 153x43 narrow/wide, 178-col v3 case).
- [ ] Fix `ReflowNarrower`/`ReflowWider`/`Buffer.Resize`/`BufferLine` wrap+clear semantics (minimal, test-proven).

## Phase 2 - Engine erase/edit (#3)
- [ ] Add sequence test: history recall (`CUU`) then `CUD`/Down rewrite leaves no stale tail (EL/CHA/CUB/ECH behavior).
- [ ] Add sequence test: repeated Backspace does not leave duplicated tail (`.sh.sh` symptom).
- [ ] Add edge-case tests: Backspace at column 0/left margin; EL(0/1/2), CHA, CUB, CUF, ECH, ED interactions used by PSReadLine/readline rewrites.
- [ ] Fix `InputHandler` / `Terminal.Backspace` only as required by failing tests.

## Phase 3 - Avalonia render/control (#1 control side, #2 artifact)
- [ ] Add/extend 256-color render/buffer baseline test (38;5/48;5 cube + 232-255 greyscale ramp, cell alignment).
- [ ] Add/extend post-shrink clear/no-stray-remnant render test (targets ring/`°` artifact layer).
- [ ] Add/extend wide-CJK occupancy/box-drawing smoke assertions where deterministic.
- [ ] Add/extend initial-resize test: first real arrange/attach emits measured cols/rows (not 80x24 default); same-size arrange no-op/no storm.
- [ ] Apply minimal Avalonia fix only if tests expose control/render defect.

## Phase 4 - Corpus / verification
- [ ] Add minimal deterministic fixtures derived from `visual-errors` scripts (text/escape fixtures; manifest metadata where useful).
- [ ] Run `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`.
- [ ] Run `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release`.
- [ ] Run `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug`.
- [ ] Run `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Release`.
- [ ] Record outcomes/remaining risks in plan or handoff note; confirm no unrelated regressions.

## Handoff / not in this repo
- [ ] CsSshClient.net: initial PTY resize on tab attach/startup + Desktop regression test (`SshTerminalTransportAdapter`/VM) - tracked outside XtermSharp.Net.
- [ ] CsSshClient.net 0.1.14: visual golden harness / PNG diff artifacts.
