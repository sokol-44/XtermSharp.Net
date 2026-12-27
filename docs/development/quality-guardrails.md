# Quality guardrails

Local guardrails for behavior-preserving refactor work.

## Commands

- `pwsh -NoProfile -File tools/dev.ps1 quality-report [-Path src] [-CcnThreshold 15] [-LengthThreshold 80]` - report-only lizard/jscpd hotspots and duplicates (SKIP when tools missing).
- `pwsh -NoProfile -File tools/dev.ps1 quality-gate [-Path src] [-MaxCcn 100] [-MaxNloc 450] [-MaxDuplicateLinePercent 7.0]` - fails when complexity/duplication budgets are exceeded (SKIP when tools missing).
- `pwsh -NoProfile -File tools/dev.ps1 check` - runs lint, build, format, analyze, quality-gate, quality-report, test (quality-gate/quality-report soft-fail/SKIP when lizard/jscpd are missing; real budget violations fail).

## Budget gate

`tools/dev-lib/quality-gate.ps1` (invoked via `tools/dev.ps1 quality-gate`) enforces regression budgets (current-baseline friendly):

- max function CCN: 100 (`lizard -C`)
- max function length (NLOC/length as reported by lizard): 450 (`lizard -L`)
- max duplicated line percent (jscpd): 7.0%

The gate is intentionally a regression backstop, not a full cleanup target. Reduce budgets only after hotspots are actually refactored.
