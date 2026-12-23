# 0.2.24 - DECSTBM margins / SR / SL / DECIC / DECDC (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G4).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Confirm baseline failure for G4 fixtures (10 DECSTBM/margin/SR/SL/DECIC/DECDC fixtures).
- [x] T2 Fix DECSTBM margin interactions required by `t0070/t0071/t0072/t0074/t0076/t0078`.
- [x] T3 Fix SR/SL behavior required by `t600/t601`.
- [x] T4 Fix DECIC/DECDC behavior required by `t602/t603`.
- [x] T5 Promote G4 fixtures: remove passing names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.
- [x] T6 Run verification and record evidence in `plan.md`.

## Verification

- [x] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` — PASS (76 passed, 0 failed, net8.0+net10.0; includes promoted G4 fixtures).
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` — PASS (XtermSharp.Net.Tests 105/105, Skia 14/14, Avalonia 122/122 per target framework).

## Notes / evidence

- Baseline (2026-12-23, G4 fixtures temporarily enabled, before fix): **Failed 8 / Passed 68 / Total 76** (net8.0 + net10.0).
  - Failing: `t0070-DECSTBM_LF`, `t0071-DECSTBM_IND`, `t0072-DECSTBM_NEL`, `t0078-DECSTBM_CPL_CNL`, `t600-DECSTBM_SR`, `t601-DECSTBM_SL`, `t602-DECSTBM_DECIC`, `t603-DECSTBM_DECDC`.
  - Already passing (no code change needed): `t0074-DECSTBM_SU_SD`, `t0076-DECSTBM_IL_DL`.
- Fix (minimal, G4 scope):
  - `InputHandler.cs`: CNL (CSI E) now uses `CursorDown` + margin-aware line home (was ignoring scroll region); CPL (CSI F) made margin-aware line home; SR/SL dispatch added (`CSI Ps SP A` / `CSI Ps SP @`) instead of misrouting to CUU/ICH; Print/REP wrap no longer scrolls scroll region when cursor is below scroll bottom at screen bottom.
  - `Terminal.cs`: `Index()` fixed to scroll only at `ScrollBottom` (not when cursor is below scroll region); added `ScrollLeft`/`ScrollRight` for SR/SL; `InsertColumn`/`DeleteColumn` now guard outside scroll/margins, use inclusive scroll-bottom row range, and use `EraseAttr()`.
  - `TerminalCommandExtensions.cs`: added `csiSL`/`csiSR`.
- Promoted: all 10 G4 fixtures removed from `not_implemented.txt`.
