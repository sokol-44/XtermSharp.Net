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

- (pending execution)
