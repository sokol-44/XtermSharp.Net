# 0.2.24 - DECSTBM margins / SR / SL / DECIC / DECDC (plan)

## Overview

G4 slice of the terminal-compatibility backlog: fix DECSTBM scroll-margin behavior and dependent operations (including SR/SL/DECIC/DECDC) required by 10 xterm conformance fixtures. This is the highest-risk conformance cluster.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility` (terminal compatibility backlog), slice **G4**.
- Copied context: runtime review (2026-12-22, Windows + Debian rig) confirmed these 10 fixtures fail and share DECSTBM/margin semantics.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- 10 fixtures listed below (DECSTBM + margin interactions + SR/SL/DECIC/DECDC).
- Minimal buffer/scroll/cursor/insert-delete-column behavior needed by these fixtures.
- Remove those 10 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.

Out of scope:
- G1/G2/G3 fixtures.
- G5 IRM/NLM (0.2.25, stashed code).
- G6 `t0504-vim` (re-evaluate after G1-G4).
- Any unrelated refactor/fix.

## Fixtures (G4)

- `t0070-DECSTBM_LF`
- `t0071-DECSTBM_IND`
- `t0072-DECSTBM_NEL`
- `t0074-DECSTBM_SU_SD`
- `t0076-DECSTBM_IL_DL`
- `t0078-DECSTBM_CPL_CNL`
- `t600-DECSTBM_SR`
- `t601-DECSTBM_SL`
- `t602-DECSTBM_DECIC`
- `t603-DECSTBM_DECDC`

## Behavior notes (implementation-facing)

- `DECSTBM` sets top/bottom scroll margins; LF/IND/NEL/SU/SD/IL/DL/CPL/CNL must respect margins as fixtures expect.
- `SR` (CSI `Ps S`) / `SL` (CSI `Ps T` in some forms? verify per fixture/handler mapping): scroll up/down within margins as required by fixtures.
- `DECIC` / `DECDC` insert/delete columns within margins/line area as required by fixtures.
- Confirm exact CSI/ESC dispatch and parameter defaults against fixture behavior during implementation.

## Architecture / risk notes

- High risk: touches scroll-region boundaries, line feed/index/next-line behavior, and column insert/delete paths.
- Do not regress G0/G3 scroll behavior; run full conformance + full suite.
- Prefer landing in small verified increments inside the version (but keep commits per task rule during execution).

## Phased tasks

1. Confirm baseline failures for all 10 G4 fixtures.
2. Fix DECSTBM margin interactions for LF/IND/NEL/SU/SD/IL/DL/CPL/CNL subset.
3. Fix SR/SL behavior within margins.
4. Fix DECIC/DECDC behavior within margins.
5. Remove passing G4 fixture names from `not_implemented.txt` (only when passing).
6. Run verification and record evidence.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`

## Dependencies / handoff

- Recommended after G1-G3 (0.2.21-0.2.23).
- G6 (`t0504-vim`) should be re-evaluated after G1-G4; do not include here.
- Do not mix with G5 stashed code.

## Outcome / evidence

- Baseline (2026-12-23, G4 fixtures temporarily enabled, before fix): **Failed 8 / Passed 68 / Total 76** (net8.0 + net10.0).
  - Failing: `t0070-DECSTBM_LF`, `t0071-DECSTBM_IND`, `t0072-DECSTBM_NEL`, `t0078-DECSTBM_CPL_CNL`, `t600-DECSTBM_SR`, `t601-DECSTBM_SL`, `t602-DECSTBM_DECIC`, `t603-DECSTBM_DECDC`.
  - Already passing: `t0074-DECSTBM_SU_SD`, `t0076-DECSTBM_IL_DL` (G3 IL/DL/SU/SD fixes already satisfied DECSTBM variants).
- Fixes (minimal, G4 scope):
  - `InputHandler.cs`: CNL (CSI `E`) used screen-rows clamp and ignored scroll region -> now uses `CursorDown` + margin-aware line home. CPL (CSI `F`) made margin-aware line home. SR/SL were misrouted (`CSI Ps SP A` treated as CUU, `CSI Ps SP @` treated as ICH) because handlers ignored `collect` -> now dispatch on space intermediate to SR/SL. Print/REP wrap scrolled scroll region when cursor was below scroll bottom at screen bottom (`Y >= ScrollBottom`) -> now only scrolls at `Y == ScrollBottom`; below-region screen-bottom keeps Y.
  - `Terminal.cs`: `Index()` scrolled when cursor was below scroll region (`newY > ScrollBottom`) -> now matches LineFeedBasic (scroll only at `ScrollBottom`, no-op at screen bottom). Added `ScrollLeft`/`ScrollRight` (margin/scroll-region guarded). `InsertColumn`/`DeleteColumn` now no-op outside scroll/margins, loop includes `ScrollBottom`, and use `EraseAttr()`.
  - `TerminalCommandExtensions.cs`: added `csiSL`/`csiSR`.
- Promoted (removed from `not_implemented.txt`): all 10 G4 fixtures (`t0070-DECSTBM_LF`, `t0071-DECSTBM_IND`, `t0072-DECSTBM_NEL`, `t0074-DECSTBM_SU_SD`, `t0076-DECSTBM_IL_DL`, `t0078-DECSTBM_CPL_CNL`, `t600-DECSTBM_SR`, `t601-DECSTBM_SL`, `t602-DECSTBM_DECIC`, `t603-DECSTBM_DECDC`).
- Verification (final):
  - `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` — **Passed 76 / Failed 0 / Skipped 0** (net8.0 + net10.0).
  - `dotnet test XtermSharp.Net.slnx -c Debug` — **0 failed** (`XtermSharp.Net.Tests` 105/105 net8.0+net10.0, `XtermSharp.Net.Skia.Tests` 14/14, `XtermSharp.Net.Avalonia.Tests` 122/122).

- T6 verification run completed on 2026-12-23 (see results above).
