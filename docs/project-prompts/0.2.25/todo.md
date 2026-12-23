<TMP> - IRM/NLM mode fix (G5) (todo)

## Source / scope

- Source work item: workspace project `20261221-1945-terminal-compatibility`, slice **G5 (IRM/NLM)**.
- **Scope rule:** This source work item is the only scope of this version. No unrelated fixes/features.

## Tasks

- [x] T1 - IRM/REP fix
  - [x] Make REP respect insert mode (shift cells right before writing repeated glyph/spacer) for `t0100-IRM`.
  - [x] Confirm fix is scoped to REP/IRM interaction.

- [x] T2 - LNM/VT/FF fix
  - [x] Add internal `NewLineMode` state and reset it in terminal reset paths.
  - [x] Wire mode 20 set/reset to `NewLineMode`; VT/FF perform CR only when `NewLineMode` is set.
  - [x] Preserve existing VT/FF/LF behavior when LNM is off (`t0012-VT`, `t0013-FF` remain passing).

- [x] T3 - Baseline promotion + verification
  - [x] Remove `t0100-IRM` and `t0101-NLM` from `not_implemented.txt`.
  - [x] Run `dotnet test XtermSharp.Net.slnx -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests"` (Windows) and record result. — PASS (net8.0+net10.0: 76 passed, 0 failed, 0 skipped).
  - [x] Run `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) and record result. — PASS (Tests 100/100 net8.0+net10.0, Skia.Tests 14/14, Avalonia.Tests 122/122).
  - [x] Record final verification commands/outcomes in `plan.md`.

- [x] T4 - Version completion
  - [x] Confirm no unrelated fixes/features included (scope limited to G5 IRM/LNM + `not_implemented.txt` promotion).
  - [x] Update repo docs if needed (`README.md`, `AGENTS.md`, `CHANGELOG.md`, `.devin/wiki.json`, `docs/*`) or record explicit "no doc updates needed". — No repo doc updates needed.
  - [x] Commit per task following `docs/development/git-workflow.md` (`Milestone 0.2.25 - T[X] ...`).
  - [x] Create lightweight tag `v0.2.25` on the last task commit after final verification is green (unless user explicitly directs otherwise).

## Notes

- G5 fixtures promoted: `t0100-IRM`, `t0101-NLM`.
- `not_implemented.txt` now has 20 remaining fixtures.
- G1 remains unresolved (t0080/t0082/t0083/t0084) — not in scope.