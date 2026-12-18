# 0.2.8 - CI format import-order fix (XtermSharp.Net)

## Overview

Fix the `CI` workflow failure on `main` caused by `dotnet format --verify-no-changes` import-order errors in two test files. The failure blocks the "Verify formatting (Linux only)" step in `.github/workflows/ci.yml`, so build/tests do not run.

Source of truth:
- User-reported CI failure: https://github.com/sokol-44/XtermSharp.Net/actions/runs/50153981783 (push to `main` @ `daa6344f99bef76ca13b41979a671d72a413be95`, 2026-12-17)
- CI workflow: `.github/workflows/ci.yml` (format check: `dotnet format --verify-no-changes --no-restore`, Linux only)
- Formatting rule: `.editorconfig` (`dotnet_sort_system_directives_first = true`)

## Scope

- Only scope of this version: fix the CI formatting failure caused by import-order violations reported by run 50153981783. No unrelated fixes/features.
- In scope:
  - `tests/XtermSharp.Net.Avalonia.Tests/TerminalControlSearchZoomTests.cs` - move `System.Text` into the System-first import group / satisfy `dotnet format` import ordering.
  - `tests/XtermSharp.Net.Tests/TerminalDiagnosticsTests.cs` - reorder non-System usings to satisfy `dotnet format` (expected: `XtermSharp.Net` before `Xunit` when System directives are first and remaining sorted).
- Out of scope:
  - Any other formatting changes not required by the CI failure.
  - Fuzz/release workflow changes (they do not run `dotnet format` and are currently passing).
  - Engine/control behavior changes, test behavior changes, dependency changes.

## Architecture / risk notes

- Low risk: import-order-only change; no runtime behavior impact.
- The local Windows checkout may show CRLF end-of-line noise for some files; this is not the CI failure. Verify against the same command CI runs (`dotnet format --verify-no-changes --no-restore`) and confirm only the intended files change.
- `dotnet format` is the authoritative check (matches CI).

## Task List

### T1: Confirm failing format errors

- [x] Reproduce/confirm the reported import-order errors with `dotnet format XtermSharp.Net.slnx --verify-no-changes --no-restore`.
- [x] Confirm the failure set matches CI evidence (the two in-scope files) and note any local-only noise separately (do not widen scope without evidence).
  - Confirmed IMPORTS errors (only): `tests/XtermSharp.Net.Avalonia.Tests/TerminalControlSearchZoomTests.cs(1,1)` and `tests/XtermSharp.Net.Tests/TerminalDiagnosticsTests.cs(1,1)`.
  - Local Windows-checkout noise: many ENDOFLINE (CRLF) errors reported by `dotnet format` on this machine; not present in Linux CI evidence and out of scope. Verification for this version uses targeted IMPORTS confirmation plus post-fix format/build/test evidence.

### T2: Fix import ordering

- [x] Reorder `using` directives in `tests/XtermSharp.Net.Avalonia.Tests/TerminalControlSearchZoomTests.cs` to satisfy `.editorconfig` / `dotnet format`.
- [x] Reorder `using` directives in `tests/XtermSharp.Net.Tests/TerminalDiagnosticsTests.cs` to satisfy `.editorconfig` / `dotnet format`.
- [x] Keep edits minimal (no unrelated refactors).

### T3: Verify

- [x] `dotnet format XtermSharp.Net.slnx --verify-no-changes --no-restore` - no `IMPORTS` errors remain (the CI failure is fixed). On this Windows checkout the command still exits non-zero due to local CRLF `ENDOFLINE` noise across many files (checkout artifact; Linux CI did not report these). Evidence: `dotnet format ... --verify-no-changes --no-restore 2>&1 | Select-String "IMPORTS"` => no matches.
- [x] `dotnet build XtermSharp.Net.slnx -c Release` passes (0 warnings, 0 errors).
- [x] `dotnet test XtermSharp.Net.slnx -c Release` passes (net8.0+net10.0: XtermSharp.Net.Tests 100+100 passed, XtermSharp.Net.Avalonia.Tests 115+115 passed; 0 failed).
- [x] Record verification outcome in this plan and `todo.md`.

## Verification

From `XtermSharp.Net/`:

```powershell
dotnet format XtermSharp.Net.slnx --verify-no-changes --no-restore
dotnet build XtermSharp.Net.slnx -c Release
dotnet test XtermSharp.Net.slnx -c Release
```

## Dependencies / handoff

- No cross-repo dependency. `CsSshClient.net` is not affected.
- CI should be re-run/observed after push to confirm green (not verifiable locally beyond the same format command).

## Outcome

- Fixed CI import-order failure (`IMPORTS`) in the two in-scope test files.
- Verification (Windows, 2026-12-18): no `IMPORTS` errors reported by `dotnet format --verify-no-changes --no-restore` (full command still reports local Windows CRLF ENDOFLINE noise only); `dotnet build XtermSharp.Net.slnx -c Release` PASS (0 warnings, 0 errors); `dotnet test XtermSharp.Net.slnx -c Release` PASS (net8.0+net10.0: 100+100 core tests, 115+115 Avalonia tests, 0 failed).
- CI observation on GitHub Actions after push/tag remains the authoritative Linux confirmation.
