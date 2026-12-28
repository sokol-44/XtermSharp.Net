# 0.2.43 - Plan - C# XML documentation comments completeness

## Source / scope

- **Source work item:** workspace project `docs/projects/20261228-2113-csharp-doc-comments-completeness/` (C# XML doc-comments completeness planning for XtermSharp.Net / CsSshClient.net).
- **Spec reference (authoritative):** https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments
- **Scope rule:** This source work item is the only scope of this version (no unrelated fixes/features).
- **Baseline:** `XtermSharp.Net` `0.2.42` (`71ea0e0`, tag `v0.2.42`), clean working tree at start.
- **Affected repo:** `XtermSharp.Net` only.

## Architecture / risk notes

1. **Doc-only change:** no runtime behavior changes; risk is limited to incorrect/misleading docs or XML syntax errors. Build/format/tests must remain green.
2. **File scope:** "all files" from the source request is interpreted as all non-generated C# source files in `src/`, `tests/`, and `tools/` (`*.cs`) that are part of the repo. Exclusions: `obj/`, `bin/`, generated assembly attributes (`*.AssemblyAttributes.cs`, `*.AssemblyInfo.cs` under obj), and other tool-generated artifacts.
3. **Completeness boundary (default, recorded):** all public, internal, protected, and protected-internal types and members receive spec-compliant XML doc comments (`summary` required; `param`/`typeparam`/`returns`/`value`/`exception` as applicable by signature/contract). Private members receive XML docs when non-obvious or when they form important behavior/invariants; trivial private members may be left undocumented only if the containing file is otherwise complete and the omission is intentional (recorded). Test methods are documented where it adds value; test classes/fixtures get summaries.
4. **Tag style:** prefer `///` single-line doc comments per spec; keep tags well-formed XML.
5. **Doc enforcement (D3=B):** enable CS1591 and selected Roslynator doc rules to enforce doc-comment completeness; keep scope limited to documentation/guardrails (no unrelated refactors/renames).

## Phased tasks / checkpoints

- **T1 - Baseline + version docs:** confirm baseline, create version spec/plan/todo/decision log, inventory C# source files and record exclusions/boundary.
- **T2 - Core library docs (`src/XtermSharp.Net`):** audit and complete XML docs for core terminal engine files.
- **T3 - Skia/Avalonia/Fonts library docs (`src/XtermSharp.Net.Skia`, `src/XtermSharp.Net.Avalonia`, `src/XtermSharp.Net.Fonts.Universal`):** audit and complete XML docs for rendering/font/avalonia packages.
- **T4 - Tests/tools docs (`tests/`, `tools/` C#):** audit and complete XML docs for test and tool C# source files per boundary.
- **T5 - Verification + docs/changelog + tag:** run full verification, update `CHANGELOG.md` / `.devin/wiki.json` / `README.md` / `AGENTS.md` as needed, record outcomes, commit, and create lightweight tag `v0.2.43` on the last task commit.

## Verification commands (run in `XtermSharp.Net`)

```powershell
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test XtermSharp.Net.slnx --no-build
dotnet format XtermSharp.Net.slnx --verify-no-changes --severity warn
pwsh -NoProfile -File tools/dev.ps1 lint
pwsh -NoProfile -File tools/dev.ps1 check
pwsh -NoProfile -File tools/dev.ps1 check-security
```

## Dependencies / handoff notes

- Work in `XtermSharp.Net` only; one repo at a time.
- Commits follow `docs/development/git-workflow.md`: `Milestone 0.2.43 - T[X] [short comment]`, one commit per `Tx`, commit immediately when each `Tx` finishes.
- Create lightweight `v0.2.43` tag on the last task commit after final verification is green.
- CsSshClient.net follow-up (proposed 0.2.37) is separate and not started by this version.

## Inventory (T1)

- Non-generated C# source files (`*.cs`, excluding `obj/`, `bin/`): **106** total.
  - `src/XtermSharp.Net`: 45 files
  - `src/XtermSharp.Net.Skia`: 8 files
  - `src/XtermSharp.Net.Avalonia`: 7 files (+ 1 `Properties/AssemblyInfo.cs`)
  - `src/XtermSharp.Net.Fonts.Universal`: 3 files
  - `samples/XtermSharp.Net.Avalonia.Demo`: 4 files
  - `tests/XtermSharp.Net.Tests`: 12 files
  - `tests/XtermSharp.Net.Avalonia.Tests`: 17 files
  - `tests/XtermSharp.Net.Skia.Tests`: 3 files
  - `tools/XtermSharp.Net.Fuzz`: 2 files
- Heuristic gap scan (files with no `/// <summary>` or `/// <inheritdoc`): 19 files (starting point; partial gaps exist in other files).
- Exclusions: `obj/`, `bin/` generated artifacts (assembly attributes/info under `obj/`); no vendored C# source found.

## Outcome / source references

- Status: **complete** - T1-T5 committed, final verification green, lightweight tag `v0.2.43` created on the last task commit (MinVer tag-driven; no `<Version>` bump).
- Verification outcomes (2026-12-28):
  - `dotnet build XtermSharp.Net.slnx -c Debug` PASS (0 warnings, 0 errors).
  - `pwsh -NoProfile -File tools/dev.ps1 check` PASS (`lint=0, build=0, format=0, analyze=0, quality-gate=0, quality-report=0, test=0`; tests: 16+16+162+162+122+122 passed, 0 failed, 0 skipped).
  - `dotnet format whitespace XtermSharp.Net.slnx` + fuzz harness used to normalize CRLF/LF line endings in touched files.
- D3=B enforcement: `CS1591`, `RCS1138`, `RCS1139` enabled as warnings; `RCS1140/1141/1142/1181` enabled as suggestions.
- Sources: workspace project `docs/projects/20261228-2113-csharp-doc-comments-completeness/`; C# doc comments spec https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/documentation-comments; `XtermSharp.Net` baseline `v0.2.42` (`71ea0e0`, tag `v0.2.42`).
