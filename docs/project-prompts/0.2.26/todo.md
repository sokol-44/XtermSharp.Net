# 0.2.26 - Vim composite conformance (G6) (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G6, composite validation).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Confirm baseline failure for `t0504-vim` (after G1-G5) and record evidence.
- [x] T2 Investigate root cause (first divergence / responsible sequence-handler) and record findings.
- [x] T3 Implement minimal fix required by `t0504-vim`.
- [x] T4 Promote `t0504-vim`: remove from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.
- [x] T5 Run verification (Windows + Debian Linux rig) and record evidence in `plan.md`.

## Verification

- [x] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (Windows) - 76/76 net8.0+net10.0
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) - Tests 105/105, Skia 14/14, Avalonia 122/122 per TF (net8.0+net10.0), 0 failed
- [x] Same relevant `dotnet test` verification on Debian Linux rig (`pwshdotnet@192.168.0.12`, Debian 13 / .NET SDK 10.0.404, commit 567804b) - conformance 76/76, Tests 105/105, Skia 14/14, Avalonia 122/122 per TF (net8.0+net10.0), 0 failed

## Notes / evidence

- Pre-prep re-check (2026-12-23, Windows, not_implemented cleared temporarily): **Failed 1 / Passed 75 / Total 76** (net8.0 + net10.0), failing `t0504-vim`.
- First diff: expected begins `t0005-CR.in               t0024-CUD.in           t0056-ED.in`; actual begins `t0007-space_at_end.text   t0026-CNL.text         t...`
- (pending root-cause / fix evidence)
