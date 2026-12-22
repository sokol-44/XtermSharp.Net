# 0.2.17 - Package/library info public API (todo)

## Source

- User request (2026-12-22, this conversation): add small public `LibraryInfo` API (same name/structure) to all 4 XtermSharp.Net subpackages (object + JSON), Fonts.Universal additionally exposes fonts info; update docs with `docs/library-usage.md`.
- Follow-up decision (2026-12-22): add `GitCommitShort` (8 characters) to the common structure.
- Follow-up decision (2026-12-22): include 3 pre-existing `dotnet format` ENDOFLINE failures in scope.
- Spec: `../0.2.17-package-info-api.md`
- Plan: `plan.md`

## Scope (only scope of this version)

This work item is the only scope of this version (no unrelated fixes/features).

- [x] T1 - Create version prompt structure (`0.2.17-package-info-api.md`, `0.2.17/plan.md`, `0.2.17/todo.md`).
- [x] T2 - Implement `LibraryInfo` in `XtermSharp.Net`, `XtermSharp.Net.Skia`, `XtermSharp.Net.Avalonia`, `XtermSharp.Net.Fonts.Universal` (plus font metadata types for Universal) and update `PublicAPI.Unshipped.txt`.
- [x] T3 - Add `docs/library-usage.md` (how to use + external API + short examples) and update docs links (`README.md` docs section).
- [x] T4 - Fix in-scope pre-existing format failures (`tests/XtermSharp.Net.Avalonia.Tests/GridExport.cs`, `GridExportTests.cs`, `SelectedGlyphFixtureTests.cs`) and run build/tests/format verification; record outcome.

## Verification

- [x] `dotnet build XtermSharp.Net.slnx -c Release` - PASS (0 warnings, 0 errors)
- [x] `dotnet test XtermSharp.Net.slnx -c Release` - PASS (472 passed, 0 failed: 100+100 core, 14+14 skia, 122+122 avalonia)
- [x] `dotnet format XtermSharp.Net.slnx --verify-no-changes` - PASS (workspace warnings only; no format errors)

## Notes

- No unrelated fixes/features.
- `GitCommitShort` is 8 chars (from `SourceRevisionId`/commit metadata or informational version `+...` suffix; empty when unavailable).
- T4 format note: `dotnet format` initially reported ENDOFLINE on 3 Avalonia test files; normalizing to LF on disk resolved the check and produced no git diff (files already LF in repo / checkout EOL artifact). Final full `dotnet format --verify-no-changes` passes.
