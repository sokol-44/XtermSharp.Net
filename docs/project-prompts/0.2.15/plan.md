# Plan - 0.2.15 Fix CI hangs and Linux SkiaSharp test failures

## Source / scope

- Source: user request (2026-12-22) + `docs/project-prompts/0.2.15-fix-ci-hangs-skia-linux.md`.
- Scope: this version only. Fix CI/release hang + Linux SkiaSharp test failures; shorten CI runtime safely (no unrelated fixes/features).

## Known failures (evidence)

1. **Linux SkiaSharp native library missing (Skia.Tests, net8.0 + net10.0)**
   - `Unable to load shared library 'libSkiaSharp'...` in `XtermSharp.Net.Skia.Tests` (FontPackSubsetTests).
   - Fails on ubuntu-latest and ubuntu-24.04-arm; windows passes.
   - Seen in CI 51022871890 (ubuntu-24.04-arm failed fast; ubuntu-latest hung after same failure).

2. **CI hang after test failure (ubuntu-latest)**
   - CI 51022871890: after Skia.Tests net10.0 failure, xUnit reported `[FATAL ERROR] Xunit.Sdk.TestPipelineException` then job hung ~30 min until cancelled; orphan processes included `dotnet` and `XtermSharp.Net.Skia.Tests`.
   - Release 51022897997 cancelled after ~30 min in Build/test/pack (same symptom likely).

3. **CI runtime too long / no timeout guard**
   - No `timeout-minutes` on jobs; hung test blocks runner until manual cancel.

## Tasks

- T1: Fix SkiaSharp native assets on Linux.
  - Add appropriate `SkiaSharp.NativeAssets.Linux` (or `SkiaSharp.NativeAssets.Linux.NoDependencies`) package reference where needed (likely `XtermSharp.Net.Skia.Tests` and/or `XtermSharp.Net.Skia`/consuming test projects) so libSkiaSharp loads on ubuntu runners.
  - Confirm package version matches `SkiaSharp` 3.119.4.
- T2: Add CI safety limits to prevent hangs.
  - Add `timeout-minutes` to CI/release jobs (e.g. 10-15 min).
  - Add `dotnet test --blame-hang --blame-hang-timeout 120s` (or similar) so hangs fail fast with diagnostics.
- T3: Shorten CI execution time (safe).
  - Consider running tests for net10.0 only in CI (`--framework net10.0`) while keeping net8.0 build; or split by TFM with bounded time. Document choice.
  - Keep coverage for Skia/Avalonia/Terminal tests; do not silently disable.
- T4: Verify locally and in GitHub Actions; record results.

## Verification

- `dotnet build XtermSharp.Net.slnx -c Release`
- `dotnet test XtermSharp.Net.slnx -c Release` (and Linux CI run)
- CI green, bounded runtime.

## Risks

- NativeAssets package choice may affect published consumers; prefer test-only reference if sufficient.
- Reducing TFM test matrix in CI trades coverage for speed; keep net8.0 build/pack validation.
