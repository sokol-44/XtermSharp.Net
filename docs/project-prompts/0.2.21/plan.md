# 0.2.21 - Tab stops (HT/HTS/CHT/CBT) (plan)

## Overview

G1 slice of the terminal-compatibility backlog: implement tab-stop handling so the 4 tab-related xterm conformance fixtures pass, then promote them from `not_implemented.txt`.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility` (terminal compatibility backlog), slice **G1**.
- Copied context: runtime review (2026-12-22, Windows + Debian rig) confirmed these 4 fixtures fail and form a coherent tab-stop cluster.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- `t0080-HT`, `t0082-HTS`, `t0083-CHT`, `t0084-CBT`.
- Minimal terminal/input-handler/buffer tab-stop behavior needed by these fixtures.
- Remove those 4 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.

Out of scope:
- G2 `t0027-CPL`, `t0040-REP`.
- G3 `t0017-SD`, `t0051-IL`, `t0052-DL`.
- G4 DECSTBM/margins/SR/SL/DECIC/DECDC fixtures.
- G5 IRM/NLM (separately tracked as 0.2.25; code stashed).
- G6 `t0504-vim`.
- Any unrelated refactor/fix.

## Behavior notes (implementation-facing)

- `HT` (C0 `\t`): move cursor to next tab stop; respect line width / buffer bounds as xterm fixture expects.
- `HTS` (ESC `H`): set a tab stop at current cursor column.
- `CHT` (CSI `Ps I`): cursor forward tabulation by `Ps` tab stops (default 1).
- `CBT` (CSI `Ps Z`): cursor backward tabulation by `Ps` tab stops (default 1).
- Confirm default tab stops and interaction with existing cursor movement/wrap state during implementation; keep behavior fixture-driven.

## Architecture / risk notes

- Touch only tab-stop state and handlers needed for HT/HTS/CHT/CBT.
- Risk: off-by-one at right margin / end-of-line and interaction with pending wrap state.
- Risk control: run target conformance filter and full suite; promote fixtures only after pass.

## Phased tasks

1. Confirm current failures for the 4 fixtures (baseline).
2. Implement minimal tab-stop model + HT/HTS/CHT/CBT handling.
3. Remove 4 fixture names from `not_implemented.txt` after they pass.
4. Run verification and record evidence.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`

## Dependencies / handoff

- Depends on G0 baseline cleanup (0.2.20, done).
- G5 IRM/NLM code is stashed (`g5-v0.2.25-cs ...`) and tracked as 0.2.25 docs; do not mix.
- `not_implemented.txt` currently keeps G5 promotion active (t0100/t0101 removed) per planning instruction.

## Outcome / evidence

- Baseline (2026-12-23, G1 fixtures temporarily enabled): **Failed 4 / Passed 72 / Total 76** (net8.0 + net10.0) — `t0080-HT, t0082-HTS, t0083-CHT, t0084-CBT`.
- Fix applied (minimal, G1 scope): `Buffer.HasPendingWrap`/`DeferredWrap` flag; `Print()` resolves `DeferredWrap` by wrapping to next line before normal print; `Tab()`/`CursorForwardTab()` no-op when pending wrap active; `TabSet()` sets clamped column without clearing deferred wrap; `CursorBackwardTab()` moves to previous tab stop(s) then re-arms `DeferredWrap` when pending wrap was active and autowrap is on.
- After fix (G1 fixtures enabled): **Failed 2 / Passed 74 / Total 76** (net8.0 + net10.0). Passing now: `t0082-HTS`, `t0084-CBT`. Remaining: `t0080-HT`, `t0083-CHT`.
- Reopen decision (user): fix terminal behavior was requested, but evidence proved terminal behavior is correct for the mismatch; resolution = narrow documented conformance waiver + behavior-locking unit tests (no trim-rule change, no fixture text change).
- Proof (t0080/t0083 row 4): cells identical to `t0007-space_at_end` row 9 (`[0:code=32,w=1,attr=131328] [1:code=32,w=1,attr=131328] [2:code=0...]`); `TranslateToString(trimRight:true)` returns `"  "` as required by `t0005-CR`/`t0007-space_at_end`; `t0080/t0083` `.text` expects `""` for that row (upstream snapshot mismatch). Research: `docs/projects/20261221-1945-terminal-compatibility/research/research-question-g1-pending-wrap-tab-cbt-and-trim-conflict.md` and `-anser.md`.
- Promoted (removed from `not_implemented.txt`): `t0080-HT`, `t0082-HTS`, `t0083-CHT`, `t0084-CBT`.
- Conformance waiver: `XtermEscapeSequenceTests.KnownSnapshotMismatches` allows only the exact proven `(fixture,row,expected,actual)` mismatch for t0080/t0083 row 4; all other rows asserted.
- Added `TabStopPendingWrapTests` (5 tests): HT/CHT pending-wrap printable wrap, HT next-tab, HTS set/use, CBT pending-wrap printable wrap.
- Verification (final): conformance **Passed 76 / Failed 0 / Skipped 0** (net8.0 + net10.0).
- Full suite: **0 failed** (`XtermSharp.Net.Tests` 105/105 net8.0+net10.0, `XtermSharp.Net.Skia.Tests` 14/14, `XtermSharp.Net.Avalonia.Tests` 122/122).
