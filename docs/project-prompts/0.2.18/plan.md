# 0.2.18 - NuGet/readme/docs refresh (plan)

## Source

- User request (2026-12-22): "Make new version for XtermSharp.Net..." items 1-4 (NuGet not published packages, README outdated, library-usage.md full external API, xmldoc compatibility question).
- Spec: `../0.2.18-nuget-readme-docs-refresh.md`

## Scope (only scope of this version)

This work item is the only scope of this version (no unrelated fixes/features).

- Update README.md for all 4 shipped packages and current repo state (badges, package list, architecture/layout, compatibility/deps, usage pointers).
- Update `docs/library-usage.md` to document full external API (public types/members) for all 4 packages.
- Confirm NuGet/package coverage (release workflow already packs/pushes 4 packages) and reflect missing packages in docs/badges.
- Answer xmldoc compatibility question in version docs.

## Out of scope

- No behavior/code changes except doc comments only if strictly required for accuracy (prefer none).
- No dependency changes.

## Implementation steps

- [ ] T1 - Create version prompt structure (spec/plan/todo) and record assumptions.
- [ ] T2 - Update README.md (4 packages, badges, layout/compatibility/usage/docs links).
- [ ] T3 - Update `docs/library-usage.md` with full external API reference for all packages.
- [x] T4 - Build/test/format verification; record outcomes and xmldoc answer.

## Verification

- `dotnet build XtermSharp.Net.slnx -c Release`
- `dotnet test XtermSharp.Net.slnx -c Release`
- `dotnet format XtermSharp.Net.slnx --verify-no-changes`

## Risks / notes

- Item 1 wording is ambiguous ("XtermSharp.Net (core), XtermSharp.Net.Skia (maybe more)"). Interpreted as: add missing package visibility for Skia/Fonts.Universal in README/badges/docs; release already packs/pushes all 4.
- "Full external API" is implemented as a complete public-type/member reference derived from source/PublicAPI files (kept factual).

## Outcome

- README updated for all 4 packages (badges, package list, layout, compatibility table, Skia/fonts usage).
- docs/library-usage.md expanded with full public API reference for all 4 packages (from PublicAPI shipped+unshipped).
- Verification: build PASS (0 warnings/errors), tests PASS (472 passed, 0 failed), format PASS.
- xmldoc (item 4): compatible with C# XML doc comment syntax (https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/xmldoc/); project generates XML docs (GenerateDocumentationFile=true). CS1591 completeness not enforced as error.

