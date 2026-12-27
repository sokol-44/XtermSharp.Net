# 0.2.35 - Plan - InputHandler SGR/REP small extractions (XS-02)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice XS-02.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Small behavior-preserving cleanup in `InputHandler.cs`. Focus on `RepeatPrecedingCharacter` (REP) control-flow extraction; keep SGR (`CharAttributes`) changes minimal/safe.

## Phases

- T1: baseline + before evidence + confirm tests.
- T2: extract REP helpers (behavior-preserving).
- T3: verification + docs/changelog/tag v0.2.35.

## Outcome

- Completed (2026-12-27, XS-02 only). Extracted `TryWrapToNextLineForRepeat` from `RepeatPrecedingCharacter` in `InputHandler.cs` (behavior-preserving). `CharAttributes` left unchanged (already had `TryReadExtendedColor`; no further safe small split). Build/tests PASS (300 passed net8.0+net10.0 across 3 projects, 0 failed). REP lizard: 106 NLOC/CCN 36 -> 88 NLOC/CCN 29.

