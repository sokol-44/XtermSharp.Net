# 0.2.31 - ApiCompat suppression for CurAttr widening (todo)

## Scope

- Source work item: Release run `51427769456` (`v0.2.30`) ApiCompat CP0002 for `Terminal.CurAttr`.
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Record baseline: Release workflow CP0002 (net8.0 + net10.0) + local `dotnet pack` reproduction. - recorded in `plan.md`.
- [x] T2 Add `src/XtermSharp.Net/CompatibilitySuppressions.xml` (targeted CP0002 for `F:XtermSharp.Net.Terminal.CurAttr`, justification comment) and verify `dotnet pack` exit 0. - pack exit 0 (suppression generated with ApiCompatGenerateSuppressionFile and annotated).
- [x] T3 Verify on Windows: full solution tests green; record outcomes. - Tests 153/153, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [x] T4 Verify on Debian Linux rig (`pwshdotnet@192.168.0.12`); record outcomes. - pack PACK_OK; Tests 153/153, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [x] T5 Record evidence in `plan.md`, commit per Tx, tag `v0.2.31`. - evidence recorded; tag `v0.2.31` created.

## Verification

- [x] `dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj -c Release -o <temp>` (exit 0) - verified with the suppression file present
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) - 153/153, 16/16, 122/122, 0 failed
- [x] Same relevant verification on Debian Linux rig recorded - pack OK; 153/153, 16/16, 122/122, 0 failed

## Notes / evidence

- Baseline (2026-12-23): `Release NuGet Packages` run `51427769456` failed at Pack with `error CP0002: Member 'int XtermSharp.Net.Terminal.CurAttr' exists on [Baseline] ... but not on ...` (baseline `XtermSharp.Net 0.2.0`). Local reproduction confirmed; no other API breaks reported.
