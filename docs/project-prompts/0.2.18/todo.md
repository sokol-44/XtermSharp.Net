# 0.2.18 - NuGet/readme/docs refresh (todo)

## Source

- User request (2026-12-22): new version for XtermSharp.Net: (1) add to NuGet not published packages: XtermSharp.Net (core), XtermSharp.Net.Skia (maybe more); (2) modify README.md (outdated); (3) update library-usage.md to contain all information about external API; (4) xmldoc compatibility question.
- Spec: `../0.2.18-nuget-readme-docs-refresh.md`
- Plan: `plan.md`

## Scope (only scope of this version)

This work item is the only scope of this version (no unrelated fixes/features).

- [x] T1 - Create version prompt structure (`0.2.18-nuget-readme-docs-refresh.md`, `0.2.18/plan.md`, `0.2.18/todo.md`) and record assumptions.
- [ ] T2 - Update `README.md` to cover all 4 packages (badges, package list, layout, compatibility, usage/docs links).
- [ ] T3 - Update `docs/library-usage.md` with full external API reference for all packages.
- [x] T4 - Run build/test/format verification; record outcomes and xmldoc compatibility answer.

## Verification

- [ ] `dotnet build XtermSharp.Net.slnx -c Release`
- [ ] `dotnet test XtermSharp.Net.slnx -c Release`
- [ ] `dotnet format XtermSharp.Net.slnx --verify-no-changes`

## Notes

- Interpretation for item (1): release workflow already packs/pushes 4 packages (`XtermSharp.Net*`); README currently lists only 2. Update README/badges/docs to include missing Skia/Fonts.Universal (and keep core/Avalonia). User can correct if they meant something else.

## xmldoc compatibility (item 4)

- Compatible: source uses C# XML documentation comments (/// with <summary>, <param>, <returns>, <remarks>, <inheritdoc/>, <c>, <see cref=.../>) as specified by https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/xmldoc/.
- GenerateDocumentationFile is enabled (XML docs produced for builds/pack). Public API analyzers and package validation are enabled.
- Caveat: CS1591 (missing XML comments) is not explicitly enabled as an error in repo config; completeness is not fully enforced, though public APIs are documented.
