# 0.2.43 - Implementation questions / choices

## D1 - Version number

- **Context:** Workspace project proposed `XtermSharp.Net` `0.2.43` (next after `0.2.42`). The active user objective text was `0.2.42`, but `v0.2.42` is already tagged/complete in `XtermSharp.Net` (`71ea0e0`).
- **Options:**
  - [x] A - Use `0.2.43` (next available version).
  - [ ] B - Reopen/reuse `0.2.42` (not possible; already tagged/released).
- **Selected:** A
- **Comment/Reason:** `v0.2.42` already exists and is complete; `0.2.43` is the next MinVer tag-driven version. This keeps versioning monotonic and avoids retagging/rewrite.

## D2 - "All files" completeness boundary

- **Context:** User requested checking all files for completeness of programming comments per C# doc-comment spec. Repo contains product code (`src/`), tests, and C# tools.
- **Options:**
  - [x] A - Audit all non-generated C# source files in `src/`, `tests/`, and `tools/` (`*.cs`, excluding `obj/`/`bin/`). Require spec-compliant XML docs for public/internal/protected/protected-internal types and members; add docs for private members where non-obvious/important; document test types and meaningful test helpers/members.
  - [ ] B - Public API only (`src/` public members).
  - [ ] C - Every member including trivial private/test locals (maximal churn).
- **Selected:** A
- **Comment/Reason:** Matches "all files" intent while avoiding meaningless churn on generated code and trivial private implementation details; keeps changes documentation-only and reviewable. Exclusions are recorded.

## D3 - Doc-rule enforcement

- **Context:** Could enable CS1591/Roslynator doc rules as build/analyzer gates.
- **Options:**
  - [x] A - No enforcement/rule changes in this version; documentation pass only.
  - [ ] B - Enable CS1591/Roslynator doc rules (separate-scope risk/noise).
- **Selected:** A
- **Comment/Reason:** Enforcement would widen scope and may create unrelated failures/noise; this version is a comments-completeness pass only.
