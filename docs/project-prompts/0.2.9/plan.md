# 0.2.9 Plan - Avalonia 12.2.2 bump + dependency updates (20260610 follow-up)

Version: XtermSharp.Net 0.2.9 (dependency compatibility bump/maintenance).
Current version at plan time: 0.2.8 (`Directory.Build.props` / tags up to `v0.2.8`).
Source work item (primary): `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.

## Scope (only scope of this version)

- Primary: work item 20260610 remaining Avalonia 12.2.x bump/check follow-up.
- Additional bounded scope (this version only): update other dependencies/libraries to latest compatible versions where possible.
- No unrelated product fixes/features.
- Visual golden harness backlog is moved to `20261213-1215-glyph-rendering-comparison-harness` and is explicitly out of scope.

## Goal

Bump Avalonia packages to newest 12.2.x (currently 12.2.2, verified 2026-12-19 via NuGet flat container index), update other compatible dependencies/libraries where possible, and confirm XtermSharp.Net builds/tests cleanly.

## Current state (verified 2026-12-19)

- `Directory.Packages.props` pins Avalonia packages at `12.1.6`: `Avalonia`, `Avalonia.Desktop`, `Avalonia.Skia`, `Avalonia.Headless.XUnit`, `Avalonia.Themes.Fluent`.
- `Directory.Packages.props` note: `xunit.v3` MUST stay `3.2.2` because `Avalonia.Headless.XUnit 12.1.6` throws `InvalidOperationException` on newer xunit.v3. Re-evaluate this constraint when bumping `Avalonia.Headless.XUnit` to 12.2.2.
- Other packages in `Directory.Packages.props`: `MinVer 8.0.0`, `Microsoft.CodeAnalysis.PublicApiAnalyzers 4.14.0`, `NStack.Core 0.12.0`, `Microsoft.NET.Test.Sdk 18.12.0`, `xunit.v3.mtp-off 3.2.2`, `xunit.runner.visualstudio 4.0.1`, `coverlet.collector 10.1.1`, `SharpFuzz 2.2.0`.

## Plan

### A. Version/check

- [ ] Confirm newest Avalonia 12.2.x on NuGet (2026-12-19 check: `12.2.2`).
- [ ] Check compatibility notes for `Avalonia.Headless.XUnit 12.2.2` vs xunit.v3 `3.2.2` (existing constraint).
- [ ] Inventory other dependencies in `Directory.Packages.props` and identify latest compatible updates.

### B. Bump/update

- [ ] Update Avalonia package versions in `Directory.Packages.props` to chosen 12.2.x.
- [ ] Adjust xunit.v3 version only if required by bumped Avalonia headless package; keep change minimal and documented.
- [ ] Update other compatible dependencies/libraries where possible (record versions changed/skipped).
- [ ] Keep changes minimal and compatible; if a bump is risky/incompatible, record and skip it.

### C. Verification

- [x] `dotnet restore XtermSharp.Net.slnx` (PASS)
- [x] `dotnet build XtermSharp.Net.slnx -c Debug` (PASS, 0 warnings, 0 errors)
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` (PASS)
- [x] Record results/skipped bumps in todo/spec.

## Risks / notes

- Avalonia 12.1.6 -> 12.2.2 crosses a minor line; verify headless test harness and control rendering APIs.
- The xunit.v3 pin (`3.2.2`) was tied to Avalonia.Headless.XUnit 12.1.6 per existing note; after bump to 12.2.2, build/tests passed with xunit.v3 3.2.2 kept (no pin change needed).
- CsSshClient.net consumes `XtermSharp.Net.Avalonia` as a NuGet package (`[0.2.7]` currently). A XtermSharp package release/tag may be needed before CsSshClient can consume a version built against 12.2.2 (coordinate via companion 0.2.10 prompt).

## Outcome / evidence

- 2026-12-19: Avalonia packages bumped 12.1.6 -> 12.2.2 (`Directory.Packages.props`).
- 2026-12-19: Other compatible bumps: `Microsoft.NET.Test.Sdk` 18.12.0 -> 18.13.0, `xunit.runner.visualstudio` 4.0.1 -> 4.0.2, `SharpFuzz` 2.2.0 -> 2.3.0.
- 2026-12-19: Kept (not bumped): `MinVer` 8.0.0 (prerelease-only newer), `Microsoft.CodeAnalysis.PublicApiAnalyzers` 4.14.0 (prerelease newer), `NStack.Core` 0.12.0 (major), `xunit.v3.mtp-off` 3.2.2 (compat pin; 4.0.4 is major), `coverlet.collector` 10.1.1 (latest).
- 2026-12-19: `dotnet build XtermSharp.Net.slnx -c Debug` PASS (0 warnings, 0 errors).
- 2026-12-19: `dotnet test XtermSharp.Net.slnx -c Debug` PASS. `XtermSharp.Net.Tests`: 100+100 passed (net8.0+net10.0). `XtermSharp.Net.Avalonia.Tests`: 115+115 passed (net8.0+net10.0). Total 430 passed, 0 failed.
