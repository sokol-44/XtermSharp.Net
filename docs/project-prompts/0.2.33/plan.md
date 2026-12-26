# 0.2.33 - Fix Fuzz nightly seed replay (plan)

## Source work item

- GitHub Actions `Fuzz (nightly seed replay)` failures `51564059318` (2026-12-24), `51770488463` (2026-12-25), `51931060458` (2026-12-26); last green `51303319645` (2026-12-23).
- **This project item is the only scope of this version. No unrelated fixes/features.**

## Overview

The nightly Fuzz workflow has failed three times in a row at `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release` with 194 `error IDE0055: Fix formatting` diagnostics. Root cause is pre-existing tab indentation in the two standalone fuzz harness source files, newly promoted to a build error by `3931bd6` (0.2.30 T5: `dotnet_diagnostic.IDE0055.severity = warning` + `TreatWarningsAsErrors=true`). The harness is outside `XtermSharp.Net.slnx`, so neither the 0.2.0 T11 normalization nor the solution-scoped CI formatting gate ever touched it.

This is a whitespace-only fix plus a small gate extension to cover the standalone project; no runtime behavior changes.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:

- `fuzz-failure-baseline.md` documenting runs, error breakdown, root cause, and local reproduction.
- Format `tools/XtermSharp.Net.Fuzz/Program.cs` and `tools/XtermSharp.Net.Fuzz/TerminalTarget.cs` to `.editorconfig` (4 spaces, LF), whitespace-only.
- Extend the Linux formatting gate in `.github/workflows/ci.yml` (and `tools/dev.ps1 format`) with an explicit `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes --no-restore` check.
- Verification of the Fuzz Release build and committed corpus seed replay, plus solution build/tests/format on Windows and Debian Linux rig.
- Version docs, `CHANGELOG.md` note, per-Tx commits, lightweight tag `v0.2.33`.

Out of scope:

- `IDE0055` severity or `.editorconfig` rule changes.
- Adding the Fuzz project to `XtermSharp.Net.slnx`.
- Fuzz target logic, SharpFuzz version, corpus seeds, workflow schedule/permissions, or shipped library code.

## Architecture / current behavior (verified baseline)

- `.editorconfig`: `[*]` sets `indent_style = space`, `indent_size = 4`, `end_of_line = lf`, `charset = utf-8`; `[*.cs]` sets `dotnet_diagnostic.IDE0055.severity = warning`.
- `Directory.Build.props`: `EnforceCodeStyleInBuild=true`, `TreatWarningsAsErrors=true`, `CodeAnalysisTreatWarningsAsErrors=true` -> `IDE0055` is a build error on every OS.
- `XtermSharp.Net.slnx`: contains `src/`, `tests/`, `samples/` only. `tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` is intentionally standalone (SharpFuzz/libFuzzer entry point stays out of shipped gates).
- `.github/workflows/ci.yml` "Verify formatting (Linux only)": `dotnet format --verify-no-changes --no-restore` (solution only).
- `.github/workflows/fuzz-nightly.yml`: `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release`, then replays each file in `tests/XtermSharp.Net.Tests/Fixtures/FuzzCorpus/*` via `dotnet run --no-build -c Release --project tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -- "$seed"`.
- Local reproduction on `efb4e33` (Windows): Fuzz Release build fails with exactly 194 unique `IDE0055` diagnostics (7 `Program.cs`, 187 `TerminalTarget.cs`), matching CI; solution format check passes.

## Design decisions

See `implementation-questions-choices.md` (D1 recurrence guard, D2 scoped formatter). Summary: scoped `dotnet format whitespace` on the Fuzz csproj; explicit Fuzz formatting check added to CI Linux gate and `dev.ps1 format`, keeping the project out of the solution.

## Risks

- Low, whitespace-only risk: `git diff -w` empty and corpus seed replay confirm no behavior change.
- Adding a second `dotnet format` invocation to CI adds a few seconds to the Linux formatting step; it uses `--no-restore` after `dotnet restore XtermSharp.Net.slnx` plus the Fuzz build's own restore in the nightly job, so run the new check after a restore of the Fuzz project (or without `--no-restore`) to avoid restore-state errors. Verify the exact invocation locally on Windows and on the Debian Linux rig before finalizing.
- Residual: other standalone projects/tools outside the solution are not covered by this change; out of scope.

## Phased tasks / checkpoints

1. **T1 Baseline** — record failing runs, root cause and local reproduction in `fuzz-failure-baseline.md` (authored during planning; no code changes yet).
2. **T2 Formatting fix** — run scoped `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj`; confirm `git diff -w` is empty and only the two Fuzz C# files changed.
3. **T3 Recurrence guard** — extend `.github/workflows/ci.yml` Linux formatting step and `tools/dev.ps1 format` to check the standalone Fuzz project; confirm the invocation works with the workflow's restore ordering.
4. **T4 Verification** — Fuzz Release build (0 errors), corpus seed replay loop, solution format/build/tests, `dev.ps1 check`, Windows + Debian Linux rig; record evidence in `verification-evidence.md`.
5. **T5 Docs & release** — update `CHANGELOG.md`, finalize `plan.md`/`todo.md` outcomes, commit per `Tx`, create lightweight tag `v0.2.33` on the last task commit after green verification.

## Verification commands

Run from `XtermSharp.Net/`:

```powershell
dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes --no-restore
dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release
```

Corpus replay (exact nightly semantics, 5 seeds):

```bash
set -euo pipefail
shopt -s nullglob
seeds=(tests/XtermSharp.Net.Tests/Fixtures/FuzzCorpus/*)
for seed in "${seeds[@]}"; do
  echo "== replay $(basename "$seed") =="
  dotnet run --no-build -c Release --project tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -- "$seed"
done
```

Solution and repo gates:

```powershell
dotnet format --verify-no-changes --no-restore
pwsh -NoProfile -File tools/dev.ps1 check
dotnet test XtermSharp.Net.slnx -c Debug
```

Debian Linux rig (`pwshdotnet@192.168.0.12`): same Fuzz formatting check, Fuzz Release build, corpus replay, and solution format/test commands.

## Dependencies / handoff

- Depends on `v0.2.32` (`efb4e33`, current `main`/`origin`).
- After tagging `v0.2.33`, push `main` and the tag to `origin` so CI reruns and the next scheduled `Fuzz (nightly seed replay)` run verifies the fix end-to-end on GitHub runners; optionally trigger `workflow_dispatch` on `fuzz-nightly.yml` for immediate confirmation.

## Outcome / evidence

- T1 (`d219638`): baseline and root cause recorded in `fuzz-failure-baseline.md`.
- T2 (`1e10f1d`): scoped `dotnet format whitespace` converted tabs to spaces in `Program.cs` and `TerminalTarget.cs` (219 insertions / 219 deletions, `git diff -w` empty).
- T3 (`0868149`): `.github/workflows/ci.yml` and `tools/dev.ps1 format` now explicitly verify `tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` without adding it to the solution or changing `IDE0055` severity.
- T4 (`f54f372`): Windows and Debian Linux rig verification passed — Fuzz Release build 0 warnings/errors, all 5 corpus seeds replayed, `dev.ps1 check` PASS, solution tests 162/162 + 16/16 + 122/122 on both TFMs. Evidence in `verification-evidence.md`.
- Completion: all tasks T1–T5 done; lightweight tag `v0.2.33` created on the final verified commit; push to `origin/main` hands off to GitHub CI and the next nightly Fuzz run.
