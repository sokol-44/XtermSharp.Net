# 0.2.17 - Package/library info public API (plan)

## Source

- User request (2026-12-22, this conversation): add a small public `LibraryInfo` API (same name/structure) to all 4 XtermSharp.Net subpackages, returning package metadata as object/JSON; Fonts.Universal additionally exposes fonts info. Add `docs/library-usage.md` with usage and external API examples.
- Follow-up decision (2026-12-22): add `GitCommitShort` (8 characters).
- Follow-up decision (2026-12-22): include 3 pre-existing `dotnet format` ENDOFLINE failures in scope.
- Spec: `../0.2.17-package-info-api.md`

## Scope (only scope of this version)

This work item is the only scope of this version (no unrelated fixes/features).

1. Add `LibraryInfo` (same name) to each package namespace:
   - `XtermSharp.Net.LibraryInfo`
   - `XtermSharp.Net.Skia.LibraryInfo`
   - `XtermSharp.Net.Avalonia.LibraryInfo`
   - `XtermSharp.Net.Fonts.Universal.LibraryInfo` (+ `FontsInfo`/pack/file/build types)
2. Common fields: `PackageId`, `Version`, `InformationalVersion`, `GitCommitShort` (8 chars), `AssemblyVersion`, `Url`, `RepositoryUrl`, `License`, `Description`, `Authors`, `Copyright`, `FrameworkDescription`.
3. Fonts.Universal extra: `Fonts` with pack name, primary/lazy/status, font file/family/source/version/sha256/license/licenseFile/modified/rfnSafeNote/sourceFile/sourceSha256, and build provenance.
4. API shape: `static LibraryInfo Get()` + `string ToJson(bool indented = false)` + `ToString()` JSON.
5. Update `PublicAPI.Unshipped.txt` for all 4 packages.
6. Docs: add `docs/library-usage.md`; link from docs/README as appropriate.
7. Fix in-scope pre-existing format failures in 3 Avalonia test files (ENDOFLINE).

## Out of scope

- No runtime behavior changes.
- No new package references.
- No font asset/manifest content changes.

## Implementation steps

- [x] T1 - Create version prompt structure (spec/plan/todo) for 0.2.17.
- [x] T2 - Add `LibraryInfo` API to core/Avalonia/Skia/Fonts.Universal + PublicAPI.Unshipped updates.
- [x] T3 - Add `docs/library-usage.md` and docs links.
- [x] T4 - Fix in-scope format failures and run build/tests/format verification; record outcome.

## Verification

Run from `XtermSharp.Net/`:

- `dotnet build XtermSharp.Net.slnx -c Release` - PASS (0 warnings, 0 errors)
- `dotnet test XtermSharp.Net.slnx -c Release` - PASS (472 passed, 0 failed)
- `dotnet format XtermSharp.Net.slnx --verify-no-changes` - PASS (workspace warnings only)

## Risks / notes

- PublicApiAnalyzers requires PublicAPI.Unshipped.txt updates for every new public symbol.
- Fonts.Universal adds extra public types; keep names stable and documented.
- JSON is hand-rolled (no reflection-based serializer) to remain trim/AOT friendly.

## Outcome

- Implemented `LibraryInfo` (same name/structure) in all 4 packages.
- Added `GitCommitShort` (8 chars) to common structure per follow-up decision.
- Added `docs/library-usage.md` and README docs link.
- Fixed in-scope pre-existing ENDOFLINE format failures in 3 Avalonia test files.
- Build/tests/format pass.
