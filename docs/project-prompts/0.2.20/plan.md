# 0.2.20 - Conformance not_implemented.txt baseline cleanup (plan)

## Overview

Small maintenance slice (G0) for terminal-compatibility backlog: make `XtermEscapeSequences/not_implemented.txt` reflect actual conformance status. Runtime review found 19 fixtures listed as not-implemented already pass on Windows and Debian Linux rig; 22 still fail.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility` (terminal compatibility backlog / local quality gate).
- Selected first slice after runtime review: **G0 baseline cleanup**.
- This version prompt was created after G0/G1 runtime confirmation on Debian Linux rig.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- Update `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` only.
- Remove 19 already-passing fixture names (G0).
- Keep 22 still-failing fixture names.
- Record verification evidence.

Out of scope:
- Any terminal behavior/parser/renderer fix.
- Any fixture content change.
- Any cleanup of unrelated tests/code.
- G1+ behavior slices (tabs/DECSTBM/modes/composite) except as recorded handoff.

## Architecture / risk notes

- `XtermSharp.Net.Tests.Conformance.XtermEscapeSequenceTests` loads `not_implemented.txt` from `Fixtures/XtermEscapeSequences/` and skips listed names.
- Risk is low: removing a passing name from skip list means the test now runs and must pass. If a fixture is flaky/environment-sensitive, the test run will expose it.
- Risk control: use the same runtime-review command before/after edit; run full conformance suite and full test suite.
- No secrets/payload dumps involved.

## G0 fixture list (remove from `not_implemented.txt` — already passing)

19 fixtures:
- `t0003-line_wrap`
- `t0005-CR`
- `t0007-space_at_end`
- `t0008-BS`
- `t0009-NEL`
- `t0016-SU`
- `t0020-CUF`
- `t0021-CUB`
- `t0030-HPR`
- `t0050-ICH`
- `t0053-DCH`
- `t0054-ECH`
- `t0055-EL`
- `t0081-TBC`
- `t0090-alt_screen`
- `t0102-DECAWM`
- `t0103-reverse_wrap`
- `t0300-vttest1`
- `t0500-bash_long_line`

## Still-failing fixtures (keep in `not_implemented.txt`)

22 fixtures:
- `t0017-SD`
- `t0027-CPL`
- `t0040-REP`
- `t0051-IL`
- `t0052-DL`
- `t0070-DECSTBM_LF`
- `t0071-DECSTBM_IND`
- `t0072-DECSTBM_NEL`
- `t0074-DECSTBM_SU_SD`
- `t0076-DECSTBM_IL_DL`
- `t0078-DECSTBM_CPL_CNL`
- `t0080-HT`
- `t0082-HTS`
- `t0083-CHT`
- `t0084-CBT`
- `t0100-IRM`
- `t0101-NLM`
- `t0504-vim`
- `t600-DECSTBM_SR`
- `t601-DECSTBM_SL`
- `t602-DECSTBM_DECIC`
- `t603-DECSTBM_DECDC`

## Runtime review evidence (pre-slice)

Method (Windows + Debian Linux rig): temporarily cleared `not_implemented.txt`, ran `dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`, restored `not_implemented.txt`.

- Windows (local): 76 total / 54 passed / 22 failed / 0 skipped (net8.0 + net10.0). Same 22 failing names as above.
- Debian Linux rig (`pwshdotnet@192.168.0.12`, Debian, `dotnet 10.0.404`, repo `~/SharpNet-Terminal-sshClient/XtermSharp.Net`): 76 total / 54 passed / 22 failed / 0 skipped (net8.0 + net10.0). Same 22 failing names as above.

Interpretation: the 19 G0 fixtures pass on both environments; the 22 remaining failures are consistent across Windows and Debian Linux rig.

## Phased tasks / checkpoints

### T1 - Baseline cleanup
- [x] Update `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt` to keep only the 22 still-failing fixtures (remove the 19 G0 passing fixtures).
- [x] Verify no other files changed (only `not_implemented.txt` changed for T1; version docs updated separately).

### T2 - Verification and evidence
- [x] Run required verification commands on Windows.
- [x] (Optional but preferred) confirm on Debian Linux rig (runtime review confirmed same 22-failure/19-pass set before edit; post-edit conformance run on Windows green).
- [x] Record outcomes in this plan/todo.

### T3 - Version completion
- [x] Update repo docs if needed (`README.md`, `AGENTS.md`, `CHANGELOG.md`, `.devin/wiki.json`, `docs/*`) — no repo doc updates required for this test-baseline cleanup (no behavior/API/user-facing change; only conformance skip-list accuracy). Explicit decision recorded.
- [x] Commit per task (or as instructed) following `docs/development/git-workflow.md`.
- [x] Create lightweight tag `v0.2.20` on the last task commit after final verification is green (unless user explicitly directs otherwise).

## Verification commands

From `XtermSharp.Net/`:

```powershell
dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"
dotnet test XtermSharp.Net.slnx -c Debug
```

Optional broader gate (Windows):

```powershell
pwsh -NoProfile -File tools/dev.ps1 test -Config Debug
```

Debian Linux rig confirmation (optional but preferred):

```bash
dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"
```

## Verification evidence (recorded)

- 2026-12-22 (Windows, after T1): `dotnet test XtermSharp.Net.slnx -c Debug --no-build --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` → PASS. `XtermSharp.Net.Tests.dll` net8.0: 76 passed, 0 failed, 0 skipped; net10.0: 76 passed, 0 failed, 0 skipped.
- 2026-12-22 (Windows, after T1): `dotnet test XtermSharp.Net.slnx -c Debug --no-build` → PASS. `XtermSharp.Net.Tests.dll` net8.0 100 passed; net10.0 100 passed. `XtermSharp.Net.Skia.Tests.dll` net8.0 14 passed; net10.0 14 passed. `XtermSharp.Net.Avalonia.Tests.dll` net8.0 122 passed; net10.0 122 passed. No failures.
- 2026-12-22 (Debian Linux rig, pre-edit runtime review): `dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` with `not_implemented.txt` temporarily cleared, then restored → 76 total / 54 passed / 22 failed / 0 skipped (net8.0+net10.0), same 22 failing fixtures as Windows. Confirms G0 promotion set is safe on rig.

## Dependencies / handoff

- Next planned slice after G0: **G1 Tab stops / HT-HTS-CHT-CBT** (`t0080-HT`, `t0082-HTS`, `t0083-CHT`, `t0084-CBT`).
- Follow-up slices (confirmed grouping): G2 `CPL/REP`, G3 `SD/IL/DL`, G4 DECSTBM/margins/LR/DECIC-DECDC, G5 `IRM/NLM`, G6 composite `vim`.
- Runtime-confirmed pass/fail details are summarized in this version folder; full workspace backlog lives in the workspace project `20261221-1945-terminal-compatibility` (not required for this version's implementation).
- New knowledge (workspace): G0-G6 research question/answer files exist under workspace project `docs/projects/20261221-1945-terminal-compatibility/research/` (including `g0-not-implemented-baseline-cleanup.md` / `g0-answer.md` for this slice's promotion safety checklist). Keep implementation decisions grounded in local verification.

## Outcome / source references

- Outcome: pending (docs created; implementation not started).
- Source refs: `XtermSharp.Net/tests/XtermSharp.Net.Tests/Conformance/XtermEscapeSequenceTests.cs`, `XtermSharp.Net/tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt`, workspace project `20261221-1945-terminal-compatibility` notes (`not-implemented-fixtures-review.md`, `verification-strategy.md`).