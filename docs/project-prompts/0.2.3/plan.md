# 0.2.3 - ReflowWider wrapped-line copy hardening

## Overview
Small patch release fixing a `ReflowWider` out-of-range edge case when copying wrapped lines during width increase reflow.

Source of truth: tag `v0.2.3` / commit `4f1cced`.

## Scope
- In scope: `XtermSharp.Net` reflow widen copy bounds; regression test.
- Out of scope: unrelated reflow/render/erase behavior, Avalonia control changes, diagnostics.

## Task List
- [x] Task 1: Add/adjust reflow regression test covering wrapped-line copy during wider reflow.
- [x] Task 2: Harden `ReflowWider` wrapped-line copy against out-of-range access.

## Verification
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Release` (as applicable)

## Outcome
- Fixed by `4f1cced` (`fix: harden ReflowWider wrapped-line copy against out-of-range`).
- Tagged `v0.2.3`.
