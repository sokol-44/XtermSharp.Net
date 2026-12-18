# 0.2.8 - CI format import-order fix (XtermSharp.Net) TODO

## Source / scope

- [x] Source: user-reported CI failure (run 50153981783, `CI` workflow, `dotnet format --verify-no-changes --no-restore` import-order errors on `main` @ `daa6344`). No `docs/work-items/*` file; scope defined by this prompt.
- [x] Scope confirmed: fix the CI formatting failure caused by import-order violations reported by run 50153981783. No unrelated fixes/features.

## T1: Confirm failing format errors

- [x] Reproduce/confirm import-order errors with `dotnet format XtermSharp.Net.slnx --verify-no-changes --no-restore`.
- [x] Confirm failure set matches CI evidence (only the 2 in-scope files) or note local-only noise separately. (IMPORTS errors confirmed for the 2 files only; ENDOFLINE noise is local Windows CRLF checkout artifact, out of scope.)

## T2: Fix import ordering

- [x] Fix `using` order in `tests/XtermSharp.Net.Avalonia.Tests/TerminalControlSearchZoomTests.cs`.
- [x] Fix `using` order in `tests/XtermSharp.Net.Tests/TerminalDiagnosticsTests.cs`.
- [x] Keep diff minimal (import order only).

## T3: Verify

- [x] `dotnet format XtermSharp.Net.slnx --verify-no-changes --no-restore` - no `IMPORTS` errors remain (CI failure fixed). Full command still non-zero on Windows due to local CRLF ENDOFLINE checkout noise only (not reported by Linux CI).
- [x] `dotnet build XtermSharp.Net.slnx -c Release` passes (0 warnings, 0 errors).
- [x] `dotnet test XtermSharp.Net.slnx -c Release` passes (net8.0+net10.0: 100+100 core, 115+115 Avalonia, 0 failed).
- [x] Plan/todo updated with outcomes.

## Out of scope

- [ ] No unrelated formatting/behavior/dependency changes.
- [ ] No workflow changes (fuzz/release already passing).
- [ ] No CsSshClient.net changes.
