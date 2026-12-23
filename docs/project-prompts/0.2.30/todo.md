# 0.2.30 - CI formatting fix (InputHandler.cs) (todo)

## Scope

- Source work item: CI run `51423963459` formatting failure (follow-up to `20261221-1945-terminal-compatibility` G9).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Record baseline: CI failure annotations + local `dotnet format whitespace --verify-no-changes` reproduction. - recorded in `plan.md` (blame: 4-line Allman-brace diff from 0.2.25 lambdas).
- [x] T2 Fix formatting: Allman braces for `SetExecuteHandler(11, ...)` / `SetExecuteHandler(12, ...)` lambdas in `InputHandler.cs` (scoped formatter run only). - applied via `dotnet format whitespace --include`; `git diff -w` empty (whitespace-only).
- [x] T3 Verify on Windows: formatting gate clean + full solution tests green; record outcomes. - format exit 0; Tests 153/153, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [ ] T4 Verify on Debian Linux rig (`pwshdotnet@192.168.0.12`); record outcomes.
- [ ] T5 Record evidence in `plan.md`, commit per Tx, tag `v0.2.30`.

## Verification

- [x] `dotnet format whitespace XtermSharp.Net.slnx --verify-no-changes` (clean) - exit 0
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) - 153/153, 16/16, 122/122, 0 failed
- [ ] Same relevant verification on Debian Linux rig recorded

## Notes / evidence

- Baseline (2026-12-23): CI run `51423963459` failed at "Verify formatting (Linux only)" (ubuntu-latest + ubuntu-24.04-arm); windows-latest job passed. Local reproduction flags `InputHandler.cs`; formatter diff = 4 lines (Allman braces on execute-handler lambdas from 0.2.25).
