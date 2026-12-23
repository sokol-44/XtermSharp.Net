# 0.2.30 - CI formatting fix (InputHandler.cs) (plan)

## Overview

The GitHub Actions CI run for the `v0.2.29` push failed only on the Linux formatting gate (`dotnet format whitespace --verify-no-changes`). The offending code is two execute-handler lambdas in `InputHandler.cs` whose opening braces sit on the lambda line instead of the repo's Allman style. Fix is whitespace-only; this version exists so the fix is tracked, verified and tagged per repo discipline.

## Source work item

- CI run `51423963459` (`XtermSharp.Net`, push `db91c2c`, 2026-12-23): `Build & Test (ubuntu-latest)` and `(ubuntu-24.04-arm)` failed at "Verify formatting (Linux only)"; `Build & Test (windows-latest)` passed.
- Follow-up to `20261221-1945-terminal-compatibility` (G9).

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:

- Format the two lambdas (`SetExecuteHandler(11, ...)` / `SetExecuteHandler(12, ...)`) in `src/XtermSharp.Net/InputHandlers/InputHandler.cs`.
- Verify formatting gate + full suite on Windows and Debian Linux rig.
- Enforce formatting in the normal build rules (`IDE0055` build diagnostic) so the CI-only gate is caught early by `dotnet build` on any OS (user directive 2026-12-23).

Out of scope:

- Logic/test changes, other files, other CI jobs, G-slice features.

## Architecture / current behavior

- `.gitattributes`: `* text=auto eol=lf` (repo is LF).
- Formatting gate is Linux-only in CI; `dotnet build`/tests do not enforce it, which is why the regression (introduced in 0.2.25) only surfaced on the next push.
- Local reproduction: `dotnet format whitespace XtermSharp.Net.slnx --verify-no-changes` reports `InputHandler.cs`.

## Design decisions

1. **Scoped formatter run** - apply the formatter only to `InputHandler.cs` (`--include`), never a repo-wide pass.
   Comment/Reason: avoids unrelated whitespace churn in a fix-only version.
2. **No test changes** - the fix is whitespace only; existing suite is the regression guard.
   Comment/Reason: `git diff -w` empty proves no behavior change.

## Phased tasks

1. Record baseline (CI failure + local reproduction).
2. Apply the Allman-brace fix to the two lambdas.
3. Verify: `dotnet format whitespace --verify-no-changes`, full suite on Windows.
4. Verify on Debian Linux rig.
5. Record evidence, commit per Tx, tag `v0.2.30`.

## Verification commands

- `dotnet format whitespace XtermSharp.Net.slnx --verify-no-changes`
- `dotnet test XtermSharp.Net.slnx -c Debug`
- Debian rig (`pwshdotnet@192.168.0.12`): same relevant verification.

## Risks

- None functional. Residual risk: other latent formatting drift in files not touched since the last push - the full `--verify-no-changes` run covers the whole solution, so it would surface here.

## Dependencies / handoff

- Depends on `v0.2.29` (already on `main`/`origin`).
- After the fix: push to `origin/main` so the CI reruns (the user's push workflow).

## Outcome / evidence

### T2 fix

- `dotnet format whitespace XtermSharp.Net.slnx --include src/XtermSharp.Net/InputHandlers/InputHandler.cs` applied exactly 4 lines of change (Allman braces for the `SetExecuteHandler(11/12, ...)` lambdas). `git diff -w` is empty (whitespace-only).
- Local note: `TabStopPendingWrapTests.cs` had a CRLF working-copy artifact (committed blob is LF); normalized the working copy, no content change (git diff empty).

### T3 verification (Windows, 2026-12-23)

- `dotnet format whitespace XtermSharp.Net.slnx --verify-no-changes`: **exit 0, no errors**.
- `dotnet test XtermSharp.Net.slnx -c Debug`: **Tests 153/153, Skia 16/16, Avalonia 122/122, Failed 0** (net8.0 + net10.0 each).

### T4 verification (Debian Linux rig, 2026-12-23)

- Rig: `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), code at `c9cca02` via git bundle, rig branch `verify-0.2.30`.
- `dotnet format whitespace XtermSharp.Net.slnx --verify-no-changes`: **FORMAT_OK** (exit 0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **Tests 153/153, Skia 16/16, Avalonia 122/122, Failed 0** (net8.0 + net10.0 each).

### T5 build-rule enforcement

- `.editorconfig` (`[*.cs]`): added `dotnet_diagnostic.IDE0055.severity = warning` with rationale. `Directory.Build.props` already sets `EnforceCodeStyleInBuild=true`, `TreatWarningsAsErrors=true`, `CodeAnalysisTreatWarningsAsErrors=true`, so a formatting slip is now a build **error** on every OS.
- Proof: a probe file with `public void Method() { var x=1; _ = x; }` failed the build with `error IDE0055` (net8.0 + net10.0); probe removed. Clean solution build: **0 warnings, 0 errors**.

### Final re-verification (after T5, commit `3931bd6`)

- Windows: `dotnet format whitespace --verify-no-changes` **exit 0**; full solution **Tests 153/153, Skia 16/16, Avalonia 122/122, Failed 0** (net8.0 + net10.0).
- Debian Linux rig: format gate **FORMAT_OK**; full solution **Tests 153/153, Skia 16/16, Avalonia 122/122, Failed 0** (net8.0 + net10.0); rig restored to its prior state afterwards.

### Completion

- T1-T5 done; formatting gate enforced at build time and green on Windows + Debian Linux rig. Lightweight tag `v0.2.30` created on the final verified commit.
