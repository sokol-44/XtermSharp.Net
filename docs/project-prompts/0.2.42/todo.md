# 0.2.42 TODO - Dev tooling consolidation + alphabetically sorted help

Source: user request in this session (2026-12-27) to plan work in `XtermSharp.Net` similar to `CsSshClient.net` `0.2.36` (dev tooling consolidation, alphabetically sorted command help, standalone tools in `tools/dev-lib/`, optional-tool soft-fail gate wiring), based on committed `0.2.41` (`995c140`, tag `v0.2.41`).

Scope rule: this source work item is the only scope of this version (no unrelated fixes/features).

Decisions locked: D1-A (`0.2.42`), D2-A (in-process `dev-lib/` modules), D3-A (sorted `$devCommands` + per-command help), D4-B (soft-fail quality steps in `check`), D5-A (defer Linux parity collector).

Status: complete (T1-T5 done, verified, tagged `v0.2.42`).

- [x] T1 Baseline + version docs (confirm `0.2.41` baseline green; spec/plan/todo/decision log, resolve D1-D5).
- [x] T2 Introduce single alphabetically sorted `$devCommands` catalog in `tools/dev.ps1`, derive `Show-Help` and add `<command> help` while preserving command behavior/errors.
- [x] T3 Move `tools/quality-report.ps1` and `tools/quality-gate.ps1` into `tools/dev-lib/` as `dev.ps1` command modules; wire switches, populate `tools/dev-lib/common.ps1`, retire root-level scripts, update `docs/development/quality-guardrails.md`.
- [x] T4 Wire `quality-report` and `quality-gate` into `dev.ps1 check` with soft-fail when `lizard`/`jscpd` are unavailable; real budget violations still fail.
- [x] T5 Full verification, update `CHANGELOG.md` / check `AGENTS.md` + `.devin/wiki.json`, record outcomes, commit and tag `v0.2.42`.
