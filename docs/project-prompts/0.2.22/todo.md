# 0.2.22 - CPL / REP (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G2).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Confirm baseline failure for G2 fixtures (`t0027-CPL`, `t0040-REP`).
- [ ] T2 Implement/fix CPL behavior required by `t0027-CPL`.
- [ ] T3 Implement/fix REP behavior required by `t0040-REP`.
- [ ] T4 Promote G2 fixtures: remove 2 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.
- [ ] T5 Run verification and record evidence in `plan.md`.

## Verification

- [ ] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- [ ] `dotnet test XtermSharp.Net.slnx -c Debug`

## Notes / evidence

- Baseline (2026-12-23, G2 fixtures temporarily enabled, before fix): **Failed 2 / Passed 74 / Total 76** (net8.0 + net10.0).
  - `t0027-CPL`: expected `"replacement"` actual `"line twoent"` (CPL double-subtracted Y).
  - `t0040-REP`: expected `"abcdefg"` actual `"abcddfg"` (REP used spatial buffer cell lookup; also broke pending-wrap cases).
