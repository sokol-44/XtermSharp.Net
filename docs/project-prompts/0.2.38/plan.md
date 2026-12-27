# 0.2.38 - Plan - EscapeSequenceParser.Parse staged extraction (XS-05)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice XS-05.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Highest-risk hotspot. Do one tiny, obviously-safe extraction only; preserve parser semantics exactly.

## Phases

- T1: baseline + before evidence + confirm tests.
- T2: one small Parse extraction (behavior-preserving).
- T3: verification + docs/changelog/tag v0.2.38.

## Outcome

- Completed (2026-12-27, XS-05 only). Extracted `TryAccumulateCsiParamDigit` from `EscapeSequenceParser.Parse` (one tiny, behavior-preserving helper; no state-machine/table changes). Build/tests PASS (300 passed net8.0+net10.0 across 3 projects, 0 failed). Lizard: Parse 326 NLOC / CCN 92 -> 317 / 89.

