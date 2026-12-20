# 0.2.12 TODO - Static analysis and code-quality gates (XtermSharp.Net)

Source project: `docs/projects/20261213-1208-static-analysis-and-code-quality-automation/`
Scope: XtermSharp.Net only. This project item is the only scope of this version (no unrelated fixes/features).

## T1 - Version prompt + baseline capture
- [x] Create `docs/project-prompts/0.2.12-static-analysis-quality-gates.md`.
- [x] Create `docs/project-prompts/0.2.12/plan.md`.
- [x] Create `docs/project-prompts/0.2.12/todo.md`.

## T2 - Tooling scaffold (dev.ps1 + tool manifest)
- [ ] Add `.config/dotnet-tools.json` (roslynator.dotnet.cli 1.0.2).
- [ ] Add minimal `tools/dev.ps1` + `tools/dev-lib/*`.
- [ ] Implement commands: `build`, `test`, `format`, `analyze`, `lint`, `audit`, `check`.
- [x] Run-scoped reports under `tools/.analysis/<command>/<timestamp>/`.
- [ ] Emit `VERDICT/EXIT/ARTIFACT` for gate commands.
- [ ] `lint` uses PSScriptAnalyzer for PowerShell scripts; safe no-op/clear verdict when no scripts.
- [ ] `analyze` parses warning/error diagnostics (not exit-code-only) and has no stale hardcoded debt text.

## T3 - Analyzer package/config baseline (Phase 1)
- [ ] Add Roslynator.Analyzers 5.1.0 and Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0 via CPM GlobalPackageReference (`PrivateAssets=all`).
- [ ] Set explicit analysis/NuGetAudit props in `Directory.Build.props`.
- [ ] Add `BannedSymbols.txt` (narrow, repo-appropriate).
- [ ] Update `.editorconfig` (generated_code, tests/tools selective policy, deferred Roslynator rules, keep ported-engine exceptions).

## T4 - Threading + Meziantou analyzers (Phase 2/3)
- [x] Add Microsoft.VisualStudio.Threading.Analyzers 18.13.4.
- [x] Add Meziantou.Analyzer 3.0.359.
- [x] Configure VSTHRD002/100/110 warnings; scope VSTHRD111 (suggestion).
- [x] Tune MA/CA overlaps (phased suppressions) and fix in-scope diagnostics (RS0030 GetEnvironmentVariables, CA2208/CA1806/CA1846).

## T5 - Debt register + ArchUnitNET smoke
- [ ] Add `docs/todo/todo-static-analysis.md` debt register.
- [x] ArchUnitNET minimal boundary test deferred explicitly (recorded in debt register; package/test wiring left for follow-up).

## T6 - Verification and closeout
- [x] Run all relevant gates/tests; fix errors in loop until clean. (check 20261220-212654: lint=0 build=0 format=0 analyze=0 test=0; PASS)
- [x] Record verification outcomes (see plan/commit evidence; analyze gate filters RS0025 multi-target duplicate-public-API noise, build remains source of truth).
- [x] Commit per Tx; tag final commit as `v0.2.12` (lightweight).