# 0.2.21 - Tab stops (HT/HTS/CHT/CBT) (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G1).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Confirm baseline failure for G1 fixtures (`t0080-HT`, `t0082-HTS`, `t0083-CHT`, `t0084-CBT`).
- [x] T2 Implement minimal tab-stop behavior (HT/HTS/CHT/CBT) required by G1 fixtures.
- [x] T3 Promote G1 fixtures: remove 4 names from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` when passing.
- [x] T4 Run verification and record evidence in `plan.md`.

## Verification

- [x] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` — PASS (76 passed, 0 failed, net8.0+net10.0; includes promoted t0082/t0084).
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` — PASS (XtermSharp.Net.Tests 100/100, Skia 14/14, Avalonia 122/122 per target framework).

## Notes / evidence

- Baseline (G1 enabled, before fix): Failed 4 / Passed 72 / Total 76 (t0080-HT, t0082-HTS, t0083-CHT, t0084-CBT).
- Fix: deferred-wrap preserved for HT/CHT at pending wrap; HTS sets tab stop at clamped column without clearing deferred wrap; CBT moves to previous tab stop and re-arms `DeferredWrap` when pending wrap was active (`Wraparound` on), allowing printable-wrap (t0084 at-end) and RI/IND clipping cases.
- Promoted: `t0082-HTS`, `t0084-CBT` removed from `not_implemented.txt`.
- Not promoted (documented mismatch): `t0080-HT`, `t0083-CHT` remain in `not_implemented.txt`. Proof: `t0080` row 4 and `t0083` row 4 buffer cells are identical to `t0007-space_at_end` row 9 (`Code=32, Width=1, Attr=131328` spaces then nulls); `TranslateToString(trimRight:true)` returns `"  "` for both, but t0080/t0083 `.text` expects `""` while t0007 expects `"  "`. No pure `BufferLine`/trim rule can satisfy both without regressing t0005/t0007. Research: `docs/projects/20261221-1945-terminal-compatibility/research/research-question-g1-pending-wrap-tab-cbt-and-trim-conflict.md` (+ answer).
