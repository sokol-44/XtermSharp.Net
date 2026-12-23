# 0.2.26 - Vim composite conformance (G6) (plan)

## Overview

G6 is the final deferred terminal-compatibility conformance slice: make the composite vim fixture `t0504-vim` pass after G1-G5 fixes, then promote it out of `not_implemented.txt`.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility`, slice **G6 - Composite validation**.
- Context copied into this version folder: G0-G5 completed (0.2.20-0.2.25). G6 was intentionally deferred until after G1-G5 because composite vim behavior was expected to depend on earlier tab/DECSTBM/mode fixes.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:
- `t0504-vim` only (single remaining fixture in `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt`).
- Minimal engine/handler/buffer fix(es) required by `t0504-vim`.
- Remove `t0504-vim` from `not_implemented.txt` only when passing.
- Verification evidence.

Out of scope:
- Any other fixtures or terminal features not required by `t0504-vim`.
- G1-G5 already-completed work.
- Fixture `.in`/`.text` edits unless concrete mismatch is proven.
- Refactors, dependency bumps, unrelated docs.

## Current evidence (before implementation)

- 2026-12-23 (Windows, after G1-G5): cleared `not_implemented.txt` temporarily and ran `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "EscapeSequence_MatchesXterm"`.
  - Result: **Failed 1 / Passed 75 / Total 76** (net8.0 + net10.0).
  - Failing fixture: `t0504-vim`.
  - First mismatch (Assert.Equal diff): expected begins `t0005-CR.in               t0024-CUD.in           t0056-ED.in`; actual begins `t0007-space_at_end.text   t0026-CNL.text         t...` (screen content shifted/misaligned).
- Fixture files: `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/t0504-vim.in` (14247 bytes) + `t0504-vim.text` (1701 bytes, 26-line screen expectation showing directory-listing layout in a vim-like session).

## Architecture / risk notes

- This is a composite fixture (real vim session capture); root cause may be a single missing behavior or an interaction of behaviors.
- Risk: tempting to broaden scope into general vim compatibility. Guardrail: fix only what `t0504-vim` proves necessary; if a larger missing feature is discovered, record evidence and request/record a scope decision before expanding.
- Investigation approach: diff expected vs actual screen, locate the first divergence point in the `.in` stream, map to command/handler, add minimal fix, rerun conformance.

## Phased tasks

1. Confirm baseline failure for `t0504-vim` (already re-confirmed after G5; record command/outcome in this version).
2. Investigate root cause (first divergence, responsible sequence/handler).
3. Implement minimal fix required by `t0504-vim`.
4. Promote fixture (remove from `not_implemented.txt`) when passing.
5. Run verification on Windows and on the Debian Linux rig and record evidence.

## Evidence

### T1 baseline (2026-12-23, Windows)

- Command: `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (with `not_implemented.txt` temporarily cleared)
- Result: **Failed 1 / Passed 75 / Total 76** (net8.0 + net10.0)
- Failing fixture: `t0504-vim`
- First diff: expected begins `t0005-CR.in               t0024-CUD.in           t0056-ED.in`; actual begins `t0007-space_at_end.text   t0026-CNL.text         t...` (screen content shifted/misaligned).
- Also: `dotnet test XtermSharp.Net.slnx -c Debug` baseline green before fix (XtermSharp.Net.Tests 105/105, Skia 14/14, Avalonia 122/122 per target framework, net8.0+net10.0) as recorded in 0.2.25.

### T2 root cause

- `t0504-vim.in` is a script/vim session: directory listing printed on normal buffer, then `ESC[?1049h` enters alt screen and vim sets `ESC[1;24r` (DECSTBM rows 1-24, 0-based scrollTop=0 scrollBottom=23). Vim exits with `ESC[?1049l`.
- In `BufferSet`, `ActivateAltBuffer`/`ActivateNormalBuffer` copied cursor (X,Y) but **did not copy scroll region or margins** (ScrollTop/ScrollBottom/MarginLeft/MarginRight are per-buffer fields).
- After 1049l the normal buffer therefore kept default scrollBottom=24 (full 25-row screen) while cursor was restored to (0,24). The post-vim shell output emitted 5 LFs at row 24; with scrollBottom==24 the engine scrolled (correct per G4 at-scroll-bottom rule), pushing the directory listing up by 5 rows.
- Expected xterm.js behavior for this fixture requires scrollBottom=23 on normal buffer after 1049l (cursor at row 24 is below scroll region => LF no-ops), so the post-vim output overwrites row 24 without scrolling. DECSTBM/DECSLRM are terminal-level settings and must survive alt-screen switches.
- Fix (minimal): copy `ScrollTop/ScrollBottom` and margins (`SetMargins`) from source to target buffer in both `ActivateAltBuffer` and `ActivateNormalBuffer`.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`
- Debian Linux rig (`pwshdotnet@192.168.0.12`, per workspace instructions): run the same relevant `dotnet test` verification for `XtermSharp.Net` on the rig and record outcome.

## Dependencies / handoff

- Depends on completed G1-G5 (0.2.21-0.2.25) already landed on `main`.
- If root cause requires behavior outside a minimal fix (large feature), stop and record evidence/decision in this folder before expanding scope.

## Outcome / evidence

### T3/T4 implementation

- Fix: `BufferSet.ActivateAltBuffer` / `ActivateNormalBuffer` now copy `ScrollTop/ScrollBottom` and margins (`SetMargins`) across buffer switches (DECSTBM/DECSLRM are terminal-level; per-buffer values caused post-1049l scroll-region mismatch).
- Promoted `t0504-vim` by removing it from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/not_implemented.txt`.

### T5 verification (Windows)

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (with not_implemented cleared during T3 check): **Passed 76/76** (net8.0 + net10.0).
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`: **Passed 105/105, Failed 0** (net8.0 + net10.0).
- `dotnet test tests/XtermSharp.Net.Skia.Tests/XtermSharp.Net.Skia.Tests.csproj -c Debug`: **Passed 14/14, Failed 0** (net8.0 + net10.0).
- `dotnet test XtermSharp.Net.slnx -c Debug` (full solution): Avalonia **Passed 122/122, Failed 0** (net8.0 + net10.0); full solution green.

### T5 verification (Debian Linux rig)

- Rig: `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), SSH via Windows OpenSSH agent (`C:\Windows\System32\OpenSSH\ssh.exe`, ED25519 agent key accepted). Code transferred to the rig as git bundle `xterm-0.2.26.bundle` (delta from `origin/main` 703066c) and checked out as branch `verify-0.2.26` at `567804b` in `~/SharpNet-Terminal-sshClient/XtermSharp.Net` (rig's own `main`/detached HEAD untouched apart from the added verify branch).
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0) — includes promoted `t0504-vim`.
- `dotnet test XtermSharp.Net.slnx -c Debug` (full solution): **XtermSharp.Net.Tests Passed 105/105, Skia Passed 14/14, Avalonia Passed 122/122, Failed 0** (net8.0 + net10.0 each); full solution green on Linux.

### Completion

- T1-T5 done. Windows + Debian Linux rig verification green. Lightweight tag `v0.2.26` created on the final verified commit.
