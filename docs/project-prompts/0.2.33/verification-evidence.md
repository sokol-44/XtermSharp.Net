# 0.2.33 Verification evidence

Date: 2026-12-26
Branch: main (T2 at `1e10f1d`, T3 at `0868149`)

## Commands

| Command | OS | Result | Evidence |
|---|---|---|---|
| `git diff -w` on `tools/XtermSharp.Net.Fuzz` | Windows | Empty (whitespace-only change) | `git diff -w --stat` no output; T2 diff 219 insertions / 219 deletions |
| `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes --no-restore` | Windows | PASS (exit 0) | console output, `tools/.analysis/format/20261226-134208-format/format.log` |
| `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release` | Windows | PASS (0 warnings, 0 errors) | console output |
| Committed fuzz corpus replay (all 5 seeds: `osc-dcs`, `osc-new`, `plain`, `sgr-cursor`, `utf8-wide`) | Windows | PASS (5/5, no crash) | `ALL_SEEDS_REPLAYED=5` |
| `pwsh -NoProfile -File tools/dev.ps1 check` | Windows | PASS (lint=0 build=0 format=0 analyze=0 test=0) | `tools/.analysis/check/20261226-134442-check/check.log` |
| `dotnet format --verify-no-changes --no-restore` + `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes` | Debian Linux rig | PASS (`SOLUTION_FORMAT_OK`, `FUZZ_FORMAT_OK`) | console output |
| `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release` + corpus replay (5 seeds) | Debian Linux rig | PASS (0 warnings, 0 errors; `ALL_SEEDS_REPLAYED=5`) | console output |
| `dotnet build XtermSharp.Net.slnx -c Release` + `dotnet test` net10.0 & net8.0 | Debian Linux rig | PASS (0 warnings, 0 errors; Tests 162/162, Skia 16/16, Avalonia 122/122 on both TFMs, Failed 0) | console output |

## Notes

- Windows `dev.ps1 check` test step: Tests 162/162, Skia 16/16, Avalonia 122/122 on both `net8.0` and `net10.0`, Failed 0.
- `dev.ps1 check` analyze step passes (exit 0) with the pre-existing Roslynator baseline diagnostics (1048 `RS0025` duplicate-symbol entries and 8 informational `RCS` diagnostics); unchanged by this version and out of scope.
- Debian Linux rig: `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), code transferred via git bundle at `0868149`, branch `verify-0.2.33`; rig restored to detached `3920d67` afterwards and temporary bundle/script removed.
- No secrets/dumps/terminal payloads added to docs or artifacts.
