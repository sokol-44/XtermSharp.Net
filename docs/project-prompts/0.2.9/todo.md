# 0.2.9 TODO - Avalonia 12.2.2 bump + dependency updates (20260610 follow-up)

Source (primary): `../../../../docs/work-items/20260610-2041-visual-reflow-erase/`.
Plan: `plan.md`.

> Scope: only this version's bounded scope (20260610 Avalonia bump follow-up + compatible dependency/library updates). No unrelated fixes/features. Visual golden harness is moved to 1215 and out of scope.

## T1 - Bump Avalonia and other compatible dependencies

- [x] Confirm newest Avalonia 12.2.x on NuGet (2026-12-19 check: `12.2.2`).
- [x] Re-evaluate `Avalonia.Headless.XUnit 12.2.2` vs xunit.v3 `3.2.2` pin noted in `Directory.Packages.props` (kept xunit.v3 3.2.2 for now; verify in T2).
- [x] Inventory other dependencies in `Directory.Packages.props` and identify latest compatible updates.
- [x] Bump `Avalonia` `12.1.6` -> `12.2.2` (`Directory.Packages.props`).
- [x] Bump `Avalonia.Desktop` `12.1.6` -> `12.2.2`.
- [x] Bump `Avalonia.Skia` `12.1.6` -> `12.2.2`.
- [x] Bump `Avalonia.Headless.XUnit` `12.1.6` -> `12.2.2`.
- [x] Bump `Avalonia.Themes.Fluent` `12.1.6` -> `12.2.2`.
- [x] Adjust xunit.v3 pin only if required; document if changed. (No change needed at bump time; kept 3.2.2.)
- [x] Update other compatible dependencies/libraries where possible (record versions changed/skipped).
  - Updated: `Microsoft.NET.Test.Sdk` 18.12.0 -> 18.13.0, `xunit.runner.visualstudio` 4.0.1 -> 4.0.2, `SharpFuzz` 2.2.0 -> 2.3.0.
  - Kept: `MinVer` 8.0.0 (8.1.0-alpha.1 is prerelease), `Microsoft.CodeAnalysis.PublicApiAnalyzers` 4.14.0 (5.11.0 pre-release), `NStack.Core` 0.12.0 (1.1.1 is major), `xunit.v3.mtp-off` 3.2.2 (compat pin), `coverlet.collector` 10.1.1 (latest).
- [x] `dotnet restore XtermSharp.Net.slnx` (PASS).

## T2 - Verify build/tests and record evidence

- [ ] `dotnet build XtermSharp.Net.slnx -c Debug` passes.
- [ ] `dotnet test XtermSharp.Net.slnx -c Debug` passes.
- [ ] Record evidence/outcome in spec/plan/todo.

## Release hygiene (when work is executed)

- [ ] Update version/changelog as needed for the actual release.
- [ ] Tag final commit with `v0.2.9` after last `Tx` commit and green verification (per workspace AGENTS).
- [ ] Coordinate CsSshClient.net dependency bump if a new XtermSharp.Net.Avalonia package is published.