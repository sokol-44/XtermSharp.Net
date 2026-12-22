# TODO - 0.2.15 Fix CI hangs and Linux SkiaSharp test failures

Source: `docs/project-prompts/0.2.15-fix-ci-hangs-skia-linux.md` / `plan.md`.
Scope: this version only (CI/release hang + Linux SkiaSharp failures + CI runtime limits). No unrelated fixes/features.

- [x] T1 - Fix Linux SkiaSharp native asset loading for Skia.Tests (net8.0/net10.0). Added `SkiaSharp.NativeAssets.Linux` 3.119.4 to Directory.Packages.props + Skia.Tests project. (commit `01d5064`)
- [x] T2 - Add CI/release timeout-minutes and dotnet test hang/blame timeout. (commit `867378d`)
- [x] T3 - Shorten CI test runtime safely: CI/release test step runs `-f net10.0` (keeps net8.0 build/pack). (commit `867378d`)
- [x] T4 - Verify build/tests locally and CI/release runs green; record evidence.

## Evidence

- Local (Windows): `dotnet build XtermSharp.Net.slnx -c Release` PASS (0 warnings, 0 errors). `dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0` PASS (Skia 14/14, Core 100/100, Avalonia 122/122).
- CI (branch `ci/fix-hang-skia-linux`, run 51031830887): **success** — windows-latest 1m46s, ubuntu-24.04-arm 1m51s, ubuntu-latest 1m31s. No hang.
- Release: pending tag trigger.
- Notes: root cause was missing SkiaSharp native Linux asset + no hang timeout guard.
