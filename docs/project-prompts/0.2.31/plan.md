# 0.2.31 - ApiCompat suppression for CurAttr widening (plan)

## Overview

The `v0.2.30` Release workflow failed at the package-validation gate because `Terminal.CurAttr` changed type from `int` to `long` in 0.2.28 (intentional, documented pre-1.0 break). The SDK's prescribed remedy is a compatibility suppression file; this version adds it with a justification and verifies pack + tests.

## Source work item

- Release run `51427769456` (`XtermSharp.Net` `v0.2.30`): `error CP0002: Member 'int XtermSharp.Net.Terminal.CurAttr' exists on [Baseline] lib/netX.0/XtermSharp.Net.dll but not on lib/netX.0/XtermSharp.Net.dll`.
- Baseline package: `XtermSharp.Net 0.2.0` (NuGet), per `Directory.Build.props`.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:

- `src/XtermSharp.Net/CompatibilitySuppressions.xml` (CP0002 for `F:XtermSharp.Net.Terminal.CurAttr`, both TFMs, with comment).
- Local `dotnet pack` verification + full suite on Windows and Debian Linux rig.

Out of scope:

- Restoring `CurAttr` binary compatibility, baseline version changes, functional changes.

## Architecture / current behavior

- `Directory.Build.props`: `EnablePackageValidation=true`, `PackageValidationBaselineVersion=0.2.0`.
- ApiCompat compares packed assemblies against the baseline package during `dotnet pack`; suppression entries are read from `CompatibilitySuppressions.xml` next to the project.
- The 0.2.0 package is in the local NuGet cache, so the failure and the fix are both reproducible offline.

## Design decisions

1. **Suppress instead of restore** - keep `public long CurAttr`.
   Comment/Reason: the widening is required for underline style/color (0.2.28); a shim `int CurAttr` beside the long field would fork state and mislead hosts. Pre-1.0 break is documented.
2. **Targeted suppression** - one diagnostic id, one member, both TFMs.
   Comment/Reason: keeps the gate meaningful for every other API.

## Phased tasks

1. Record baseline (release failure + local reproduction).
2. Add suppression file with justification.
3. Verify local `dotnet pack` exit 0 and full suite on Windows.
4. Verify on Debian Linux rig.
5. Record evidence, commit per Tx, tag `v0.2.31`.

## Verification commands

- `dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj -c Release -o <temp>`
- `dotnet test XtermSharp.Net.slnx -c Debug`
- Debian rig (`pwshdotnet@192.168.0.12`): same relevant verification.

## Risks

- Over-broad suppression hiding future breaks (mitigated: exact member only).
- Future baseline bump may make the suppression unnecessary (harmless, can be removed then).

## Dependencies / handoff

- Depends on `v0.2.30` (already on `main`/`origin`).
- Next release tag reruns the Release workflow.

## Outcome / evidence

### T1 baseline (2026-12-23, Windows)

- Release workflow `51427769456` (`v0.2.30`): Pack step failed with `error CP0002: Member 'int XtermSharp.Net.Terminal.CurAttr' exists on [Baseline] lib/net10.0/XtermSharp.Net.dll but not on lib/net10.0/XtermSharp.Net.dll` (same for net8.0). Caused by the 0.2.28 widening `Terminal.CurAttr` `int` -> `long`.
- Local reproduction: `dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj -c Release -o <temp>` -> same CP0002 for net8.0 + net10.0; no other API breaks reported. Baseline package `XtermSharp.Net 0.2.0` present in the local NuGet cache.
- No `CompatibilitySuppressions.xml` existed.

### T2 fix

- Added `src/XtermSharp.Net/CompatibilitySuppressions.xml` with two targeted CP0002 entries (`F:XtermSharp.Net.Terminal.CurAttr`, net8.0 + net10.0) and a justification comment.
- `dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj -c Release`: **exit 0** (suppression effective; no other API breaks).

### T3 verification (Windows, 2026-12-23)

- `dotnet test XtermSharp.Net.slnx -c Debug`: **Tests 153/153, Skia 16/16, Avalonia 122/122, Failed 0** (net8.0 + net10.0).

### T4 verification (Debian Linux rig, 2026-12-23)

- Rig `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), code at `b616ff5` via git bundle, rig restored afterwards.
- `dotnet pack src/XtermSharp.Net/XtermSharp.Net.csproj -c Release`: **PACK_OK** (exit 0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **Tests 153/153, Skia 16/16, Avalonia 122/122, Failed 0** (net8.0 + net10.0).

### Completion

- T1-T4 done; pack + tests green on Windows and Debian Linux rig. Lightweight tag `v0.2.31` created on the final verified commit.
