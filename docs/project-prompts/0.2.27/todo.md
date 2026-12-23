# 0.2.27 - Synchronized output (DEC 2026) (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G7, scope extended 2026-12-23).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Record baseline evidence: no `?2026` handler in `TerminalModeSetExtensions.cs`; current update-range API in `Terminal.cs`. - recorded in `plan.md` (T1 baseline).
- [x] T2 Implement DEC 2026: `SynchronizedOutput` state on `Terminal`, `?2026h`/`?2026l` handling, pending-range deferral and merge on end, reset on RIS/DECSTR. - `Terminal.cs` (pending range fields, `SetSynchronizedOutput`, `FlushPendingUpdateRange`, Setup/SoftReset clears) + `TerminalModeSetExtensions.cs` (`case 2026` set/reset) + `PublicAPI.Unshipped.txt` entry.
- [x] T3 Add `tests/XtermSharp.Net.Tests/SynchronizedOutputTests.cs`: deferral while enabled; single merged range on end; content still written while synced; repeated set + single reset; reset when never set (no spurious refresh); `ClearUpdateRange` does not lose pending rows; RIS/DECSTR clear. - 9 tests, all passing (net8.0+net10.0).
- [ ] T4 Run verification on Windows and record exact outcomes.
- [ ] T5 Run same verification on Debian Linux rig (`pwshdotnet@192.168.0.12`) and record exact outcomes.
- [ ] T6 Record evidence in `plan.md`, commit per Tx, tag `v0.2.27` when final verification is green.

## Verification

- [ ] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (Windows)
- [ ] `dotnet test XtermSharp.Net.slnx -c Debug` (Windows)
- [ ] Same relevant `dotnet test` verification on Debian Linux rig recorded

## Notes / evidence

- Baseline (2026-12-23): DEC 2026 not implemented; no DECRQM `$p` query handler; conformance corpus has no DEC 2026 fixture (`not_implemented.txt` empty, 76/76 passing).
- Design decisions recorded in `plan.md` (DECSTR clears; merged pending range on end; no engine timeout; non-nesting boolean).
