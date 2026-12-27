# Quality guardrails

Local guardrails for behavior-preserving refactor work.

## Commands

- `pwsh -NoProfile -File tools/dev.ps1 quality-report` - report-only lizard/jscpd hotspots and duplicates.
- `pwsh -NoProfile -File tools/dev.ps1 quality-gate` - fails when complexity/duplication budgets are exceeded.
- `pwsh -NoProfile -File tools/dev.ps1 check` - lint/build/format/analyze/test.

## Budget gate

`tools/quality-gate.ps1` enforces regression budgets (current-baseline friendly):

- max function CCN: 100 (`lizard -C`)
- max function length (NLOC/length as reported by lizard): 450 (`lizard -L`)
- max duplicated line percent (jscpd): 7.0%

The gate is intentionally a regression backstop, not a full cleanup target. Reduce budgets only after hotspots are actually refactored.
