# 0.2.42 - Plan - Dev tooling consolidation + alphabetically sorted help

## Source / scope

- **Source work item:** user request in this session (2026-12-27) to plan work in `XtermSharp.Net` similar to `CsSshClient.net` `0.2.36` (dev tooling consolidation, alphabetically sorted command help, standalone tools in `tools/dev-lib/`, optional-tool soft-fail gate wiring), based on committed `0.2.41` (`995c140`, tag `v0.2.41`).
- **Scope rule:** This source work item is the only scope of this version (no unrelated fixes/features).
- **Baseline:** `XtermSharp.Net` HEAD `995c140` (`v0.2.41`), clean working tree; `pwsh -NoProfile -File tools/dev.ps1 lint` PASS (0 findings).

## Self-contained context

Current tooling facts that drive this plan:

- `tools/dev.ps1` is a single ~330-line PowerShell script with `param([string]$Command, [string]$Config='Debug', [string]$Severity='warn', [string]$AnalyzeMode='Gate', [switch]$List, [switch]$Help)` and inline functions `Invoke-Build`, `Invoke-Test`, `Invoke-Format`, `Invoke-Analyze`, `Invoke-Lint`, `Invoke-Audit`, `Invoke-Check`, `Invoke-QualityReport`, `Invoke-QualityGate`, plus `Show-Help`.
- `Show-Help` hardcodes 10 commands in historical order: `build test format analyze lint audit check-security quality-report quality-gate check`. There is no per-command `<command> help` or `-List` help catalog (only `-List` enumeration inside `lint` and `audit`).
- `Invoke-QualityReport` and `Invoke-QualityGate` are child-process wrappers: `& pwsh -NoProfile -File (Join-Path $PSScriptRoot 'quality-report.ps1')` and `... 'quality-gate.ps1'`.
- `tools/quality-report.ps1` has its own `param(-Path 'src', -CcnThreshold 15, -LengthThreshold 80)`; report-first lizard/jscpd scan, prints `<tool> not found on PATH` when absent, exits 0.
- `tools/quality-gate.ps1` has its own `param(-Path 'src', -MaxCcn 100, -MaxNloc 450, -MaxDuplicateLinePercent 7.0)`; budget gate with `SKIP(not installed)` when lizard/jscpd absent, `VERDICT: FAIL` / exit 2 on budget violation.
- `tools/dev-lib/common.ps1` is a one-line scaffold (`# reserved for shared dev.ps1 helpers (minimal scaffold)`) and is not currently dot-sourced.
- `Invoke-Check` runs `@('lint','build','format','analyze','test')` and fails overall on the first non-zero step; `quality-report` and `quality-gate` are separate.
- Active docs: `docs/development/quality-guardrails.md` references `tools/quality-gate.ps1` and the three `dev.ps1` commands; `docs/development/security-guardrails.md` documents `check-security`. No `dev-commands.md`, no `justfile`, no `linux-parity` command, no Linux parity doc in this repo (the workspace Linux parity collector lives in `CsSshClient.net/tools/dev-lib/collect-linux-parity.ps1`).
- Lint scans `tools/` recursively for `*.ps1,*.psm1,*.psd1` with `Invoke-ScriptAnalyzer -Severity Warning,Error`; there is no PSScriptAnalyzer settings file, so new modules must avoid all default Warning/Error findings (including `PSUseSingularNouns`, `PSAvoidUsingWriteHost`, `PSUseBOMForUnicodeEncodedFile`).
- Versioning is tag-driven MinVer (`v<major>.<minor>.<patch>`); `Directory.Build.props` intentionally has no `<Version>`.

## Architecture / risk notes

1. **Dot-sourcing vs. child process:** command modules moved into `tools/dev-lib/` must not declare their own `param()` blocks when dot-sourced into `dev.ps1`; expose their switches as `dev.ps1` params and read `$script:DevBoundParams` (or pass bound values) inside `Invoke-DevQualityReport` / `Invoke-DevQualityGate`. Alternatively keep a thin front-end wrapper pattern if parameter isolation is needed. Decide in D2.
2. **Shared helper scaffold:** `tools/dev-lib/common.ps1` can hold `$repoRoot`, `Rel`, `Initialize-Directory`, `Write-Report`, `Write-Summary`, and optional-tool detection so `dev.ps1` and dev-lib modules share one implementation without duplicating logic.
3. **Sorted help as single source of truth:** introduce `$devCommands` sorted alphabetically and derive `Show-Help`'s command line (and optional `<command> help` dispatch) from it; a keyed `switch` makes ordering behavior-neutral. Keep `audit`/`check-security` alias semantics intact.
4. **Soft-fail gate semantics:** `quality-report` is report-first and `quality-gate` already SKIPs when `lizard`/`jscpd` are absent; when wired into `check`, missing optional tools must report SKIP (exit 0) without setting overall failure, while real `lizard`/`jscpd` budget violations still fail the gate (per D4, mirroring `CsSshClient.net` 0.2.36 D5).
5. **Quality-gate artifacts:** `quality-gate.ps1` writes `tools/.analysis/quality-gate/jscpd-report.json`; keep the same report path or document the new path in `docs/development/quality-guardrails.md` and `.gitignore` coverage.
6. **PowerShell hygiene:** LF (not CRLF), UTF-8 no-BOM, `-LiteralPath`, `Set-StrictMode -Version Latest`, `Write-Output`, approved singular-noun function names; `dev.ps1 lint` must stay at 0 findings after each task.
7. **Scope discipline:** no `src/`/`tests/`, no dependency upgrades, no budget-threshold changes, no changes in sibling repos.

## Locked decisions

- D1-A: `0.2.42` (lightweight `v0.2.42` tag on last task commit; MinVer tag-driven, no `<Version>` bump).
- D2-A: move `tools/quality-report.ps1` and `tools/quality-gate.ps1` into `tools/dev-lib/` as in-process `dev.ps1` command modules; expose their switches on `dev.ps1`; populate `tools/dev-lib/common.ps1`; retire root-level scripts; update `docs/development/quality-guardrails.md`.
- D3-A: single alphabetically sorted `$devCommands` used by `Show-Help` and dispatch, plus `<command> help`.
- D4-B: wire `quality-report` and `quality-gate` into `dev.ps1 check` with soft-fail (SKIP, exit 0) when `lizard`/`jscpd` are unavailable; real budget violations still fail.
- D5-A: defer Linux parity collector; continue using `CsSshClient.net`'s workspace collector. No `linux-parity` command/doc in this version.

## Phased tasks / checkpoints

- **T1 - Baseline + version docs:** confirm `0.2.41` baseline (`dev.ps1 lint` clean), create `0.2.42` spec, `plan.md`, `todo.md`, and decision log (`implementation-questions-choices.md`); resolve D1-D5 selections.
- **T2 - Sorted command catalog + per-command help:** introduce single alphabetically sorted `$devCommands` in `tools/dev.ps1`; derive `Show-Help` catalog and add `<command> help` while preserving all command behavior and friendly errors.
- **T3 - Consolidate `quality-report` and `quality-gate` into `tools/dev-lib/`:** move both scripts to `tools/dev-lib/`, convert to `dev.ps1` command modules with `-Path`/`-CcnThreshold`/`-LengthThreshold`/`-MaxCcn`/`-MaxNloc`/`-MaxDuplicateLinePercent` wired, populate `tools/dev-lib/common.ps1` shared helpers, retire root-level scripts, update `docs/development/quality-guardrails.md`.
- **T4 - Wire quality steps into `check` with soft-fail:** extend `Invoke-Check` steps with `quality-report` and `quality-gate`; missing `lizard`/`jscpd` => SKIP (exit 0), real budget violations => FAIL; update `Show-Help` and `quality-guardrails.md` accordingly.
- **T5 - Verification + changelog/docs + tag:** run full verification below, update `CHANGELOG.md` (and `AGENTS.md` / `.devin/wiki.json` only if needed), record outcomes in `plan.md`/`todo.md`, commit `T5`, and create lightweight tag `v0.2.42` on that commit (MinVer tag-driven; no `<Version>` bump).

## Verification commands (from repo root `XtermSharp.Net`)

```powershell
pwsh -NoProfile -File tools/dev.ps1 lint
pwsh -NoProfile -File tools/dev.ps1
pwsh -NoProfile -File tools/dev.ps1 <command> help
pwsh -NoProfile -File tools/dev.ps1 quality-report
pwsh -NoProfile -File tools/dev.ps1 quality-gate
pwsh -NoProfile -File tools/dev.ps1 check
pwsh -NoProfile -File tools/dev.ps1 check-security
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test XtermSharp.Net.slnx --no-build
dotnet format XtermSharp.Net.slnx --verify-no-changes --severity warn
```

Also verify: optional-tool SKIP behavior for `quality-report`/`quality-gate`/`check`, real budget failure path (synthetic threshold) without leaving stray files, LF/UTF-8 no-BOM on all changed text files, and no PSScriptAnalyzer findings.

## Dependencies / handoff notes

- Work in `XtermSharp.Net` only; one repo at a time.
- Commits follow `docs/development/git-workflow.md`: `Milestone [version] - T[X] [short comment]`, one commit per `Tx`, commit immediately when each `Tx` finishes; create lightweight `v0.2.42` tag on the last task commit after final verification is green.
- Done criteria follow `docs/agents/instructions/project-prompts-structure.md` Section 6 (all relevant checks run and green, outcomes recorded, README/AGENTS/CHANGELOG/.devin/wiki.json checked, tag created).
- No changes in `CsSshClient.net` or workspace-level `docs/projects/*`.

## Outcome / source references

- Status: **complete** — T1-T5 committed, final verification green, lightweight tag `v0.2.42` created on the last task commit (MinVer tag-driven; no `<Version>` bump).
- Verification outcomes (2026-12-27):
  - `pwsh -NoProfile -File tools/dev.ps1 lint` PASS (0 findings) after each task.
  - `pwsh -NoProfile -File tools/dev.ps1` / `<command> help` / `help <command>` / `-Help` show all 10 commands alphabetically (`analyze audit build check check-security format lint quality-gate quality-report test`); unknown command/switch/extra arg return exit 2 with friendly message.
  - `pwsh -NoProfile -File tools/dev.ps1 quality-report` PASS (report-only; lizard/jscpd findings reported, exit 0). `quality-gate` PASS (`lizard=PASS`, `jscpd=PASS (4.09% <= 7%)`). Synthetic budget violation (`-MaxDuplicateLinePercent 1.0`) => `VERDICT: FAIL`, exit 2.
  - Soft-fail evidence (simulated missing `lizard`/`jscpd`): `quality-gate` => `lizard=SKIP(not installed)`, `jscpd=SKIP(not installed)`, `VERDICT: PASS`, exit 0; `quality-report` => SKIP messages, exit 0.
  - `pwsh -NoProfile -File tools/dev.ps1 check` PASS (`lint=0, build=0, format=0, analyze=0, quality-gate=0, quality-report=0, test=0`; tests: 16+16+162+162+122+122 passed, 0 failed, 0 skipped).
  - `pwsh -NoProfile -File tools/dev.ps1 check-security` PASS (`devskim=0, semgrep=0, opengrep=0, nuget_vulnerable_core=0, nuget_vulnerable_avalonia=0, gitleaks=0, osv_scanner=0`).
  - `dotnet build XtermSharp.Net.slnx -c Debug` PASS (0 warnings, 0 errors) and `dotnet test XtermSharp.Net.slnx --no-build` PASS covered by `dev.ps1 check` (same run); `dotnet format --verify-no-changes` covered by `dev.ps1 check`/`format`.
- Sources: user request in this session; `CsSshClient.net` `0.2.36` (`196553f`, tag `v0.2.36`); `XtermSharp.Net` `0.2.41` (`995c140`, tag `v0.2.41`); `tools/dev.ps1`; `docs/development/quality-guardrails.md`; `docs/development/git-workflow.md`; `docs/agents/instructions/project-prompts-structure.md`.
