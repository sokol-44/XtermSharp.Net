# 0.2.34 - Plan - Terminal.cs duplicate helper extraction (XS-01)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice XS-01.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Small behavior-preserving cleanup in `Terminal.cs`: extract shared scroll-region bounds check and row cell-operation loop used by `InsertColumn`, `DeleteColumn`, `ScrollLeft`, and `ScrollRight`.

## Phases

- T1: baseline + before evidence + confirm tests.
- T2: extract helpers in Terminal.cs (behavior-preserving).
- T3: verification + docs/changelog/tag v0.2.34.

## Outcome

- Completed (2026-12-27, XS-01 only). Extracted `TryGetScrollRegionBounds` and `ApplyScrollRegionCellOperation` in `Terminal.cs` for InsertColumn/DeleteColumn/ScrollLeft/ScrollRight. Build/tests PASS (300 passed net8.0+net10.0 across 3 projects, 0 failed).

