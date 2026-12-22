# 0.2.20 - Conformance not_implemented.txt baseline cleanup (todo)

## Source / scope

- Source work item: workspace project `20261221-1945-terminal-compatibility` (terminal compatibility backlog), first slice **G0 baseline cleanup**.
- **Scope rule:** This source work item is the only scope of this version. No unrelated fixes/features.

## Tasks

- [x] T1 - Baseline cleanup
  - [x] Update `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt`: remove 19 already-passing G0 fixtures; keep 22 still-failing fixtures.
  - [x] Confirm diff is limited to `not_implemented.txt` (plus version docs/evidence if recorded).

- [x] T2 - Verification and evidence
  - [x] Run `dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (Windows) and record result. — PASS (net8.0+net10.0: 76 passed, 0 failed, 0 skipped).
  - [x] Run `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) and record result. — PASS (Tests 100/100 net8.0+net10.0, Skia.Tests 14/14, Avalonia.Tests 122/122).
  - [x] (Optional but preferred) Confirm conformance filter on Debian Linux rig and record result. — pre-edit runtime review confirmed same 22-failure/19-pass set on Debian rig (net8.0+net10.0); see `plan.md`.
  - [x] Record final verification commands/outcomes in `plan.md`.

- [x] T3 - Version completion
  - [x] Confirm no unrelated fixes/features included (scope limited to G0 `not_implemented.txt` cleanup + version docs evidence).
  - [x] Update repo docs if needed (`README.md`, `AGENTS.md`, `CHANGELOG.md`, `.devin/wiki.json`, `docs/*`) or record explicit "no doc updates needed". — No repo doc updates needed (test-baseline/skip-list cleanup only; no behavior/API/user-facing change).
  - [x] Commit per task following `docs/development/git-workflow.md` (`Milestone 0.2.20 - T[X] ...`).
  - [x] Create lightweight tag `v0.2.20` on the last task commit after final verification is green (unless user explicitly directs otherwise).

## Notes

- G0 fixtures to remove (19, already passing on Windows + Debian Linux rig 2026-12-22): `t0003-line_wrap, t0005-CR, t0007-space_at_end, t0008-BS, t0009-NEL, t0016-SU, t0020-CUF, t0021-CUB, t0030-HPR, t0050-ICH, t0053-DCH, t0054-ECH, t0055-EL, t0081-TBC, t0090-alt_screen, t0102-DECAWM, t0103-reverse_wrap, t0300-vttest1, t0500-bash_long_line`.
- Keep failing (22): `t0017-SD, t0027-CPL, t0040-REP, t0051-IL, t0052-DL, t0070-DECSTBM_LF, t0071-DECSTBM_IND, t0072-DECSTBM_NEL, t0074-DECSTBM_SU_SD, t0076-DECSTBM_IL_DL, t0078-DECSTBM_CPL_CNL, t0080-HT, t0082-HTS, t0083-CHT, t0084-CBT, t0100-IRM, t0101-NLM, t0504-vim, t600-DECSTBM_SR, t601-DECSTBM_SL, t602-DECSTBM_DECIC, t603-DECSTBM_DECDC`.
- Next slice after G0: G1 Tab stops / HT-HTS-CHT-CBT (`t0080-HT,t0082-HTS,t0083-CHT,t0084-CBT`).