<TMP> - IRM/NLM mode fix (G5) (plan)

## Overview

G5 slice from terminal-compatibility backlog: fix IRM and LNM/NLM mode semantics so the two failing conformance fixtures pass, then promote them out of `not_implemented.txt`.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility`.
- Selected slice: **G5 — IRM/NLM**.
- Failing fixtures (runtime-reviewed): `t0100-IRM`, `t0101-NLM`.
- This version uses the existing uncommitted G5 code changes as the implementation candidate.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- IRM insert-mode behavior needed for `t0100-IRM` (REP must respect insert mode).
- LNM mode 20 behavior needed for `t0101-NLM` (VT/FF perform CR when LNM is set; LF continues to follow default ConvertEol).
- Remove `t0100-IRM`, `t0101-NLM` from `not_implemented.txt`.
- Verification evidence.

Out of scope:
- G1 tabs (`t0080/t0082/t0083/t0084`), G2 `CPL/REP` general cases (`t0027,t0040`), G3 `SD/IL/DL`, G4 DECSTBM/margins/SR/SL/DECIC/DECDC, G6 `t0504-vim`.
- Public API/README/CHANGELOG changes (no user-facing API/behavior contract beyond conformance fix).

## Architecture / risk notes

- Root cause (t0100): REP (`CSI b`) wrote repeated glyphs directly (`line[buffer.X++] = cd`) and ignored `terminal.InsertMode`; with IRM on it overwrote instead of shifting/inserting. Fix: apply the same insert-mode cell-shift as Print before writing REP chars.
- Root cause (t0101): VT(11)/FF(12) were wired to `LineFeedBasic` (no CR) and then an attempted switch to `LineFeed` regressed `t0012-VT`/`t0013-FF` because `ConvertEol` defaults true in this codebase. LNM was conflated with ConvertEol. Fix: add internal `Terminal.NewLineMode`; mode 20 set/reset toggles `NewLineMode` (and keeps ConvertEol in sync on set, does not clear default ConvertEol on reset); VT/FF do CR only when `NewLineMode` is true, LF remains governed by `ConvertEol`.
- Risk: mode-state leakage across resets. Mitigated by resetting `NewLineMode` in both terminal reset paths and by full conformance + full test suite.
- Risk: REP insert-mode change affects REP users. Mitigated by t0040 still in not_implemented (not changed) and full suite/conformance pass.

## Phased tasks / checkpoints

### T1 - IRM/REP fix
- [x] Make REP respect insert mode (shift cells right before writing repeated glyph/spacer) for `t0100-IRM`.
- [x] Keep fix scoped to REP/IRM interaction.

### T2 - LNM/VT/FF fix
- [x] Add internal `NewLineMode` state and reset it in terminal reset paths.
- [x] Wire mode 20 set/reset to `NewLineMode`; VT/FF perform CR only when `NewLineMode` is set.
- [x] Preserve existing VT/FF/LF behavior when LNM is off (`t0012-VT`, `t0013-FF` remain passing).

### T3 - Baseline promotion + verification
- [x] Remove `t0100-IRM` and `t0101-NLM` from `not_implemented.txt`.
- [x] Run conformance and full test suite; record evidence.

### T4 - Version completion
- [x] Confirm no unrelated fixes/features included.
- [x] Update repo docs if needed (`README.md`, `AGENTS.md`, `CHANGELOG.md`, `.devin/wiki.json`, `docs/*`) or record explicit "no doc updates needed". — No repo doc updates needed (conformance bug fix + skip-list promotion only; no public API/README behavior change).
- [x] Commit per task following `docs/development/git-workflow.md` (`Milestone 0.2.25 - T[X] ...`).
- [x] Create lightweight tag `v0.2.25` on the last task commit after final verification is green (unless user explicitly directs otherwise).

## Verification commands

From `XtermSharp.Net/`:

```powershell
dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests"
dotnet test XtermSharp.Net.slnx -c Debug
```

## Verification evidence (recorded)

- 2026-12-23 (Windows, after fix, this run): `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (with `t0100-IRM`,`t0101-NLM` temporarily enabled) -> PASS. net8.0: 76 passed, 0 failed, 0 skipped; net10.0: 76 passed, 0 failed, 0 skipped.
- 2026-12-23 (Windows): `dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests"` -> PASS for conformance project (net8.0 76 passed, net10.0 76 passed). (Solution-level run also reports "No test matches..." for Avalonia/Skia projects, expected.)
- 2026-12-23 (Windows): `dotnet test XtermSharp.Net.slnx -c Debug` -> PASS. `XtermSharp.Net.Tests` net8.0 105 passed / net10.0 105 passed; `XtermSharp.Net.Skia.Tests` net8.0 14 passed / net10.0 14 passed; `XtermSharp.Net.Avalonia.Tests` net8.0 122 passed / net10.0 122 passed. No failures.
- Regression check: `t0012-VT` and `t0013-FF` remained passing (full conformance green).

## Dependencies / handoff

- G1 (`t0080-HT,t0082-HTS,t0083-CHT,t0084-CBT`) remains unresolved (attempted and reverted; still in `not_implemented.txt`).
- Next pending slices by confirmed grouping: G1 tabs, G2 `CPL/REP`, G3 `SD/IL/DL`, G4 DECSTBM/margins/SR/SL/DECIC/DECDC, G6 `vim` composite.

## Outcome / source references

- Outcome: code fixed, verified on Windows (2026-12-23), committed, tagged 0.2.25.
- Source refs: `src/XtermSharp.Net/Terminal.cs`, `src/XtermSharp.Net/InputHandlers/InputHandler.cs`, `src/XtermSharp.Net/InputHandlers/TerminalModeSetExtensions.cs`, `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt`, workspace project `docs/projects/20261221-1945-terminal-compatibility/research/g5-irm-nlm.md` and `g5-answer.md`.