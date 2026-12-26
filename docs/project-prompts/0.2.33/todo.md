# 0.2.33 - Fix Fuzz nightly seed replay TODO

## Source / scope

- Source work item: `Fuzz (nightly seed replay)` failures `51564059318`, `51770488463`, `51931060458` (194 `IDE0055` errors in `tools/XtermSharp.Net.Fuzz`); last green `51303319645`.
- **This project item is the only scope of this version. No unrelated fixes/features.**

## Checklist

- [x] **T1** Record failure baseline and local reproduction
  - [x] Document failing runs, error breakdown, root cause chain (`3931bd6` + tab indentation + solution exclusion), and local repro.
  - Note: recorded in `docs/project-prompts/0.2.33/fuzz-failure-baseline.md` during planning; no source code changed or committed yet.

- [ ] **T2** Fix Fuzz harness formatting (whitespace-only)
  - [ ] Run scoped `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` (only `Program.cs` and `TerminalTarget.cs`).
  - [ ] Confirm `git diff -w` is empty and `dotnet format whitespace ... --verify-no-changes --no-restore` passes.
  - [ ] Confirm `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release` succeeds with 0 warnings/errors.

- [ ] **T3** Add standalone Fuzz project to formatting gates
  - [ ] Extend `.github/workflows/ci.yml` "Verify formatting (Linux only)" to also verify `tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` (check restore ordering / `--no-restore`).
  - [ ] Extend `tools/dev.ps1 format` with the same check (covered by `dev.ps1 check`).
  - [ ] Keep `XtermSharp.Net.Fuzz.csproj` out of `XtermSharp.Net.slnx` and keep `IDE0055` severity unchanged.

- [ ] **T4** Verify build, seed replay, and full gates
  - [ ] Run the committed corpus seed replay loop (all 5 seeds) exactly as in `fuzz-nightly.yml`; all pass.
  - [ ] Run `dotnet format --verify-no-changes --no-restore`, `pwsh -NoProfile -File tools/dev.ps1 check`, `dotnet test XtermSharp.Net.slnx -c Debug` on Windows.
  - [ ] Run Fuzz format check, Fuzz Release build, corpus replay, and solution format/test on Debian Linux rig (`pwshdotnet@192.168.0.12`).
  - [ ] Record commands and outcomes in `docs/project-prompts/0.2.33/verification-evidence.md`.

- [ ] **T5** Docs and release
  - [ ] Add `0.2.33` entry to `CHANGELOG.md`; finalize `plan.md`/`todo.md` outcome notes.
  - [ ] Commit each `Tx` individually per `docs/development/git-workflow.md`.
  - [ ] After final verification is green, create lightweight tag `v0.2.33` on the last task commit.
  - [ ] Handoff: push `main` and `v0.2.33` to `origin`; confirm CI and nightly Fuzz workflow are green on GitHub.

## Notes

- One commit per `Tx`; commit message template `Milestone 0.2.33 - T[X] [short comment]`.
- No changes to `IDE0055` policy, `.editorconfig`, corpus seeds, or the shipped solution's project set.
