# 0.2.36 - Plan - DECSET/DECRESET symmetry cleanup (XS-03)

## Source / scope

- **Source work item:** `docs/projects/20261226-1622-refactoring-clean-code/` slice XS-03.
- **Scope rule:** This source work item/slice is the only scope of this version (no unrelated fixes/features).

## Overview

Small, safe symmetry cleanup in `TerminalModeSetExtensions` DECSET/DECRESET. Extract only obviously identical, order-independent duplicated fragments (e.g. charset reset). Do **not** unify mode branches with different side-effect order.

## Phases

- T1: baseline + before evidence + confirm tests.
- T2: minimal symmetry cleanup (behavior-preserving).
- T3: verification + docs/changelog/tag v0.2.36.

## Outcome

- TBD.
