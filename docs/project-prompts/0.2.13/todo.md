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

- [x] F09 CJK wide char: width=2 + spacer + deterministic grid chars (`SelectedGlyphFixtureTests.F09_CjkWideChar_OccupiesTwoCells_AndAdvancesCursorByTwo`).
- [x] F12 Cherokee: deterministic codepoint cell presence/width policy (no corruption) (`F12_Cherokee_PreservesCodepointAndWidth`).
- [x] F17 combining/wcwidth: deterministic advance/width/content (no overlap/leak) (`F17_CombiningMark_DoesNotCorruptBaseOrLeakIntoNextCell`). Fixed engine bug: combining marks no longer corrupt base codepoint by numeric addition (`InputHandler.cs`).
- [x] F18 fallback policy: explicit deterministic missing/fallback behavior (no corruption) (`F18_FallbackPolicy_CodepointPreservedInBuffer_NoCorruption`).
- [x] F10 Thai: structural/policy assertion (no crash; deterministic cell sequence/width policy; no pixel shaping golden) (`F10_ThaiCombining_DoesNotCorruptBaseChar_AndDoesNotAdvanceCursor`). (Implemented together with F17 fix.)
- [x] F11 Mongolian: structural/policy assertion (no crash; deterministic width/cell policy) (`F11_Mongolian_PreservesCodepointAndWidth`). (Implemented together with selected fixture tests.)
  - Verification: `dotnet test ... --filter "FullyQualifiedName~SelectedGlyphFixtureTests"` PASS (net8.0 + net10.0, 6/6).

## T3 - Verification + finalize

- [x] `dotnet build XtermSharp.Net.slnx -c Debug` PASS.
- [x] `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GlyphHarnessTests"` PASS (net8.0 + net10.0, 11/11).
- [x] `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GridExportTests|FullyQualifiedName~SelectedGlyphFixtureTests"` PASS (net8.0 + net10.0, 1+6 / 1+6).
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` PASS (net8.0+net10.0: XtermSharp.Net.Skia.Tests 14/14, XtermSharp.Net.Avalonia.Tests 122/122; total 136/136 per framework, 272/272 overall).
- [x] Update plan/todo outcomes + final verification note.
