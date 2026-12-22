# TODO - 0.2.15 Fix CI hangs and Linux SkiaSharp test failures

Source: `docs/project-prompts/0.2.15-fix-ci-hangs-skia-linux.md` / `plan.md`.
Scope: this version only (CI/release hang + Linux SkiaSharp failures + CI runtime limits). No unrelated fixes/features.

- [ ] T1 - Fix Linux SkiaSharp native asset loading for Skia.Tests (net8.0/net10.0).
- [ ] T2 - Add CI/release timeout-minutes and dotnet test hang/blame timeout.
- [ ] T3 - Shorten CI test runtime safely (document TFM/matrix choice).
- [ ] T4 - Verify build/tests locally and CI/release runs green; record evidence.

## Evidence (to fill)

- CI:
- Release:
- Notes:
