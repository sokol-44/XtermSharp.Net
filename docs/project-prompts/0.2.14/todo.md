# TODO - 0.2.14 Arm64 CI/CD builds

Source: `docs/project-prompts/0.2.14-arm64-ci-cd.md` / `plan.md`.
Scope: this version only (arm64 CI/CD builds). No unrelated fixes/features.

- [x] T1 - Add `ubuntu-24.04-arm` to CI build/test matrix. (commit `1de1d6d`)
- [x] T2 - Local sanity build/test; push/dispatch CI; record arm64 run results.
  - Local: `dotnet build XtermSharp.Net.slnx -c Release` PASS (0 warnings, 0 errors).
  - CI run: https://github.com/sokol-44/XtermSharp.Net/actions/runs/51016565549 (branch `ci/arm64-builds`)
  - Jobs: `ubuntu-latest` failure (test), `ubuntu-24.04-arm` failure (test), `windows-latest` failure (test) - all at Test step.
  - Arm64 signal: `ubuntu-24.04-arm` ran full pipeline (restore/format/build/tests). Failure is pre-existing `XtermSharp.Net.Skia.Tests.dll (net8.0)` libSkiaSharp load failure on Linux (same on x64 ubuntu-latest). Other test projects passed on Linux jobs: Avalonia.Tests 122/122 (net8.0+net10.0), XtermSharp.Net.Tests 100/100 (net8.0+net10.0).
  - Main baseline also failing (recent CI runs on main: failure/cancelled).
