# 0.2.33 - Fix Fuzz nightly seed replay TODO

## Source / scope

- Source work item: `Fuzz (nightly seed replay)` failures `51564059318`, `51770488463`, `51931060458` (194 `IDE0055` errors in `tools/XtermSharp.Net.Fuzz`); last green `51303319645`.
- **This project item is the only scope of this version. No unrelated fixes/features.**

## Checklist

- [x] **T1** Record failure baseline and local reproduction
  - [x] Document failing runs, error breakdown, root cause chain (`3931bd6` + tab indentation + solution exclusion), and local repro.
  - Note: `d219638` recorded in `docs/project-prompts/0.2.33/fuzz-failure-baseline.md`.

- [x] **T2** Fix Fuzz harness formatting (whitespace-only)
  - [x] Run scoped `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` (only `Program.cs` and `TerminalTarget.cs`).
  - [x] Confirm `git diff -w` is empty and `dotnet format whitespace ... --verify-no-changes --no-restore` passes.
  - [x] Confirm `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release` succeeds with 0 warnings/errors.
  - Note: `1e10f1d`, 219 insertions / 219 deletions, `git diff -w` empty.

- [x] **T3** Add standalone Fuzz project to formatting gates
  - [x] Extend `.github/workflows/ci.yml` "Verify formatting (Linux only)" to also verify `tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` (check restore ordering / `--no-restore`).
  - [x] Extend `tools/dev.ps1 format` with the same check (covered by `dev.ps1 check`).
  - [x] Keep `XtermSharp.Net.Fuzz.csproj` out of `XtermSharp.Net.slnx` and keep `IDE0055` severity unchanged.
  - Note: `0868149`; `--no-restore` kept only for the solution, Fuzz check performs implicit restore.

- [x] **T4** Verify build, seed replay, and full gates
  - [x] Run the committed corpus seed replay loop (all 5 seeds) exactly as in `fuzz-nightly.yml`; all pass.
  - [x] Run `dotnet format --verify-no-changes --no-restore`, `pwsh -NoProfile -File tools/dev.ps1 check`, `dotnet test XtermSharp.Net.slnx -c Debug` on Windows.
  - [x] Run Fuzz format check, Fuzz Release build, corpus replay, and solution format/test on Debian Linux rig (`pwshdotnet@192.168.0.12`).
  - [x] Record commands and outcomes in `docs/project-prompts/0.2.33/verification-evidence.md`.
  - Note: `f54f372`; Windows + Debian Linux rig all PASS (see `verification-evidence.md`).

- [x] **T5** Docs and release
  - [x] Add `0.2.33` entry to `CHANGELOG.md`; finalize `plan.md`/`todo.md` outcome notes.
  - [x] Commit each `Tx` individually per `docs/development/git-workflow.md`.
  - [x] After final verification is green, create lightweight tag `v0.2.33` on the last task commit.
  - [x] Handoff: push `main` and `v0.2.33` to `origin`; confirm CI and nightly Fuzz workflow are green on GitHub.

## Notes

- One commit per `Tx`; commit message template `Milestone 0.2.33 - T[X] [short comment]`.
- No changes to `IDE0055` policy, `.editorconfig`, corpus seeds, or the shipped solution's project set.
