# 0.2.22 - CPL / REP (plan)

## Overview

G2 slice of the terminal-compatibility backlog: implement/fix CPL and REP so the 2 xterm conformance fixtures pass, then promote them.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility` (terminal compatibility backlog), slice **G2**.
- Copied context: runtime review (2026-12-22, Windows + Debian rig) confirmed both fixtures fail; selected as a small isolated behavior-fix slice.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- `t0027-CPL`, `t0040-REP`.
- Minimal handler/buffer behavior needed by these fixtures.
- Remove those 2 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.

Out of scope:
- G1/G3/G4/G6 fixtures and behavior.
- G5 IRM/NLM (0.2.25, stashed code).
- Any unrelated refactor/fix.

## Behavior notes (implementation-facing)

- `CPL` (CSI `Ps F`): move cursor to first column of the `Ps`-th preceding line (default 1). Respect scroll/margin behavior as required by fixture (confirm during implementation).
- `REP` (CSI `Ps b`): repeat the preceding graphic character `Ps` times (default 1). Must preserve character attributes and interact correctly with wrap/width; implementation must follow fixture-observed xterm behavior.

## Architecture / risk notes

- CPL is cursor-movement; REP touches print/repeat path and may interact with wrap/pending-wrap state.
- Risk: REP edge cases (wide chars, wrap, default param). Keep fix fixture-driven and minimal.
- Risk control: run target conformance suite and full suite.

## Phased tasks

1. Confirm baseline failure for `t0027-CPL` and `t0040-REP`.
2. Implement/fix CPL.
3. Implement/fix REP.
4. Remove 2 fixture names from `not_implemented.txt` after they pass.
5. Run verification and record evidence.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`

## Dependencies / handoff

- Recommended after G1 (0.2.21).
- Do not mix with G5 stashed code.

## Outcome / evidence

- Baseline (2026-12-23, G2 fixtures temporarily enabled, before fix): **Failed 2 / Passed 74 / Total 76** (net8.0 + net10.0).
  - `t0027-CPL`: expected `"replacement"` actual `"line twoent"` (double-subtracted Y in `CursorPrecedingLine`).
  - `t0040-REP`: expected `"abcdefg"` actual `"abcddfg"` (REP read spatial buffer cell instead of last printed graphic char; also did not handle pending-wrap like Print).
- Fix applied (minimal, G2 scope):
  - CPL: `CursorPrecedingLine` uses `terminal.CursorUp(param)` + `buffer.X = 0` (removes double-subtract; aligns with CUU/CNL semantics).
  - REP: track last printed graphic char in `InputHandler` (`_lastGraphicChar`), cleared on cursor-movement/control dispatch (CUB/CUF/CUU/CUD/CUP/CNL/CPL/CHA/HPA/VPA/Tab/CR/LF/BS etc.); REP is no-op when no preceding graphic char (matches xterm.js), repeats preceding codepoint through normal-print-like wrap/pending-wrap handling with current attrs.
- Promoted (removed from `not_implemented.txt`): `t0027-CPL`, `t0040-REP`.
- Verification (final):
  - `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` — **Passed 76 / Failed 0 / Skipped 0** (net8.0 + net10.0).
  - `dotnet test XtermSharp.Net.slnx -c Debug` — **0 failed** (`XtermSharp.Net.Tests` 105/105 net8.0+net10.0, `XtermSharp.Net.Skia.Tests` 14/14, `XtermSharp.Net.Avalonia.Tests` 122/122).
