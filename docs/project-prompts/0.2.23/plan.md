# 0.2.23 - SD / IL / DL (plan)

## Overview

G3 slice of the terminal-compatibility backlog: implement/fix scroll-down/insert-line/delete-line behavior for the 3 xterm conformance fixtures.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility` (terminal compatibility backlog), slice **G3**.
- Copied context: runtime review (2026-12-22, Windows + Debian rig) confirmed these 3 fixtures fail.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- `t0017-SD`, `t0051-IL`, `t0052-DL`.
- Minimal buffer/scroll/line-edit behavior needed by these fixtures.
- Remove those 3 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.

Out of scope:
- G1/G2/G4/G6 fixtures and behavior.
- G5 IRM/NLM (0.2.25, stashed code).
- Full DECSTBM/margin redesign beyond what these fixtures require (G4 owns DECSTBM cluster).
- Any unrelated refactor/fix.

## Behavior notes (implementation-facing)

- `SD` (CSI `Ps T`): scroll down by `Ps` lines within scroll region (default 1).
- `IL` (CSI `Ps L`): insert `Ps` blank lines at cursor row (default 1), respecting scroll region.
- `DL` (CSI `Ps M`): delete `Ps` lines at cursor row (default 1), respecting scroll region.
- Confirm scroll-region interaction during implementation; G4 handles DECSTBM-dependent fixtures.

## Architecture / risk notes

- Touches buffer line insert/delete/scroll primitives; keep region semantics aligned with existing scroll operations.
- Risk: off-by-one or scroll-region boundary regressions.
- Risk control: run target conformance suite and full suite.

## Phased tasks

1. Confirm baseline failure for `t0017-SD`, `t0051-IL`, `t0052-DL`.
2. Implement/fix SD/IL/DL behavior.
3. Remove 3 fixture names from `not_implemented.txt` after they pass.
4. Run verification and record evidence.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`

## Dependencies / handoff

- Recommended after G2 (0.2.22); before G4 DECSTBM cluster.
- Do not mix with G5 stashed code.

## Outcome / evidence

- Baseline (2026-12-23, G3 fixtures temporarily enabled, before fix): **Failed 3 / Passed 73 / Total 76** (net8.0 + net10.0).
  - `t0017-SD`: expected `"a"` actual `"                                                  "` — SD (CSI T) implementation was wrong (removed+inserted at scroll bottom instead of scrolling content down / inserting blank at scroll top). SU (CSI S) used by fixture also needed erase-attr consistency.
  - `t0051-IL`: expected `""` (row0) actual `"ef"` — IL did not move cursor to line home (left margin) per ECMA-48; row/content positioning also affected.
  - `t0052-DL`: expected `"ijklmnop"` actual `"fijklmnop"` — DL did not move cursor to line home (left margin); preserved cursor column caused overwrite at wrong column.
- Fix applied (minimal, G3 scope):
  - `src/XtermSharp.Net/InputHandlers/InputHandler.cs` — `ScrollDown` (CSI T): remove line at scroll bottom and insert blank at scroll top (scroll content down within region), use `EraseAttr()`.
  - `ScrollUp` (CSI S): keep scroll-up direction but use `EraseAttr()` for BCE consistency (t0017 uses SU+SD).
  - `InsertLines` (CSI L) / `DeleteLines` (CSI M): no-op when cursor is outside scroll region; after insert/delete move cursor to line home (`MarginLeft` when margin mode, else 0) per ECMA-48.
- Promoted (removed from `not_implemented.txt`): `t0017-SD`, `t0051-IL`, `t0052-DL`.
- Verification (final):
  - `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` — **Passed 76 / Failed 0 / Skipped 0** (net8.0 + net10.0).
  - `dotnet test XtermSharp.Net.slnx -c Debug` — **0 failed** (`XtermSharp.Net.Tests` 105/105 net8.0+net10.0, `XtermSharp.Net.Skia.Tests` 14/14, `XtermSharp.Net.Avalonia.Tests` 122/122).
