# 0.2.19 - Fix README encoding for NuGet publish (plan)

## Scope (only scope of this version)
- Fix README control char that broke v0.2.18 NuGet publish.
- Source: v0.2.18 release failure (NuGet 400 readme must be plain UTF-8 text).

## Tasks
- [x] T1 - Add version prompt structure.
- [x] T2 - Fix README control char and verify.

## Verification
- README control-char scan: PASS (no chars < 0x20 except tab/newline/cr).
- `dotnet build XtermSharp.Net.slnx -c Release` - PASS (0 warnings, 0 errors).

## Outcome
- README fixed; ready for v0.2.19 tag/publish.
