# 0.2.43 - TODO - C# XML documentation comments completeness

## Scope

- **Source work item:** `docs/projects/20261228-2113-csharp-doc-comments-completeness/`
- **Rule:** This source work item is the only scope of this version (no unrelated fixes/features).

## Tasks

- [x] T1 - Baseline + version docs: confirm `v0.2.42` baseline, create 0.2.43 spec/plan/todo/decision log, inventory non-generated C# files and record exclusions/boundary.
- [x] T2 - Core library docs (`src/XtermSharp.Net`): audit/fix XML doc comments for core terminal engine files; enable D3=B doc-comment enforcement (CS1591/RCS1138/RCS1139 as warnings, other RCS doc rules as suggestions).
- [x] T3 - Skia/Avalonia/Fonts library docs (`src/XtermSharp.Net.Skia`, `src/XtermSharp.Net.Avalonia`, `src/XtermSharp.Net.Fonts.Universal`): audit/fix XML doc comments.
- [ ] T4 - Tests/tools docs (`tests/`, `tools/` C#): audit/fix XML doc comments per boundary.
- [ ] T5 - Verification + docs/changelog + tag: run required verification, update docs/changelog/wiki as needed, record outcomes, create lightweight `v0.2.43` tag on last task commit.

## Notes

- Spec: https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments
- No behavior changes. No generated `obj/`/`bin/` edits.
- Verification outcomes: pending.