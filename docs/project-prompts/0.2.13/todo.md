# 0.2.13 TODO - Glyph grid compare + selected F09-F12/F17/F18 assertions (1215)

Source work item: `20261213-1215-glyph-rendering-comparison-harness` (selected next pass 2026-12-20, option 2).
Plan: `plan.md`. Context: `research-context.md`.

> Scope: only work item 1215 selected XtermSharp.Net follow-up (grid compare support + F09-F12/F17/F18 structural/grid assertions). No unrelated fixes/features.

## T1 - Grid JSON export helper (WP1 support)

- [x] Add test helper exporting Terminal active buffer viewport to JSON compatible with top-repo `compare-grids.mjs` (`tests/XtermSharp.Net.Avalonia.Tests/GridExport.cs`).
- [x] Include minimal stable fields: cols/rows/cursor + per-cell chars/width/fg/bg/modes/flags + isWrapped.
- [x] Add focused smoke test proving export shape/content for a known deterministic fixture (`GridExportTests.ExportViewport_KnownAscii_ProducesComparerCompatibleShape`).
  - Verification: `dotnet build tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug` PASS; `dotnet test ... --filter "FullyQualifiedName~GridExportTests"` PASS (net8.0 + net10.0, 1/1).

## T2 - F09/F12/F17/F18 structural/grid assertions

- [ ] F09 CJK wide char: width=2 + spacer + deterministic grid chars.
- [ ] F12 Cherokee: deterministic codepoint cell presence/width policy (no corruption).
- [ ] F17 combining/wcwidth: deterministic advance/width/content (no overlap/leak).
- [ ] F18 fallback policy: explicit deterministic missing/fallback behavior (no corruption).

## T3 - F10/F11 policy assertions + verification

- [ ] F10 Thai: structural/policy assertion (no crash; deterministic cell sequence/width policy; no pixel shaping golden).
- [ ] F11 Mongolian: structural/policy assertion (no crash; deterministic width/cell policy).
- [ ] `dotnet build XtermSharp.Net.slnx -c Debug` PASS.
- [ ] `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GlyphHarnessTests"` PASS.
- [ ] `dotnet test XtermSharp.Net.slnx -c Debug` PASS (or record exception).
- [ ] Update plan/todo outcomes + final verification note.
