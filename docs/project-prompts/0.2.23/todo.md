# 0.2.23 - SD / IL / DL (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G3).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Confirm baseline failure for G3 fixtures (`t0017-SD`, `t0051-IL`, `t0052-DL`).
- [ ] T2 Implement/fix SD/IL/DL behavior required by G3 fixtures.
- [ ] T3 Promote G3 fixtures: remove 3 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.
- [ ] T4 Run verification and record evidence in `plan.md`.

## Verification

- [ ] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- [ ] `dotnet test XtermSharp.Net.slnx -c Debug`

## Notes / evidence

- Baseline (2026-12-23, G3 fixtures temporarily enabled, before fix): **Failed 3 / Passed 73 / Total 76** (net8.0 + net10.0).
  - `t0017-SD`: expected `"a"` actual `"                                                  "` (SD/SU scroll behavior wrong; SD implementation removes+inserts at bottom instead of scrolling down within region).
  - `t0051-IL`: expected `""` (row0) actual `"ef"` (IL/DL do not move cursor to line home / left margin; also content positioning off).
  - `t0052-DL`: expected `"ijklmnop"` actual `"fijklmnop"` (DL does not move cursor to line home; cursor col preserved so printed text overwrote at wrong column).
