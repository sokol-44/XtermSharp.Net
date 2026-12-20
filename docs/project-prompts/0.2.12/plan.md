# 0.2.12 Plan - Static analysis and code-quality gates (XtermSharp.Net)

## Source

- Workspace project: `docs/projects/20261213-1208-static-analysis-and-code-quality-automation/`
- Decisions: `implementation-choices.md` (D1-D23 selected, 2026-12-20)
- Rule matrix: `rule-adoption-matrix.md`
- This repo spec: `docs/project-prompts/0.2.12-static-analysis-quality-gates.md`

## Scope (explicit)

This version covers only static-analysis/code-quality automation for **XtermSharp.Net**. The source project item above is the only scope of this version. No unrelated fixes/features. No CsSshClient.net changes.

## Current baseline

- .NET library repo (`net8.0;net10.0`), `TreatWarningsAsErrors=true`, `Nullable=enable`, `EnableNETAnalyzers=true`, CPM (`Directory.Packages.props`), MinVer/tag versioning.
- `.editorconfig` has ported-engine formatting exceptions for `src/XtermSharp.Net/**/*.cs` and PublicApiAnalyzers surface config.
- No `tools/dev.ps1`, no Roslynator/Meziantou/Threading/BannedApi analyzer packages, no debt register.

## Decisions applied

- D1-A phased rollout; D2-A keep CPM/native model; D3-A upgrade/align Roslynator (5.1.0 / CLI 1.0.2 after verification).
- D4-A explicit NetAnalyzers Recommended + EnforceCodeStyleInBuild; D5-A NuGetAudit all/moderate.
- D6-A narrow BannedSymbols (no SSH.NET symbols). D7-A Threading.Analyzers P0 warnings, VSTHRD111 scoped. D8-A Meziantou phased/tuned.
- D9-A doc comments silent globally, gradual on public API only (no mass placeholders). D10-B re-evaluated: RCS1043 N/A keep silent; RCS1161 deferred; RCS1194 deferred.
- D11-A tests/tools selective (keep P0 safety). D12-A generated_code exclusions + preserve engine exceptions.
- D13-A Roslynator gate parses warning/error diagnostics (not exit-code-only). D14-A minimal dev.ps1 (`build,test,format,analyze,lint,audit,check`).
- D15-A/D16-A optional gitleaks/OSV-Scanner wrappers (skip when missing). D17-A minimal ArchUnitNET boundaries.
- D18-A debt register in `docs/todo/todo-static-analysis.md`. D19-A local dotnet tool manifest. D20-A not applicable (no stale XtermEngine refs expected) but verify.
- D21-A add `check` meta-command; D22-B add `lint` (PSScriptAnalyzer, safe no-op/clear when no scripts); D23-A run-scoped reports + VERDICT/EXIT/ARTIFACT.

## Phases / tasks

### T1 - Version prompt + baseline capture
- Create version prompt/spec/plan/todo (this folder). Record baseline and scope.

### T2 - Tooling scaffold (dev.ps1 + tool manifest)
- Add `.config/dotnet-tools.json` pinning `roslynator.dotnet.cli` 1.0.2.
- Add minimal `tools/dev.ps1` + `tools/dev-lib/*` with commands: `build`, `test`, `format`, `analyze`, `lint`, `audit`, `check`.
- Implement run-scoped report dirs under `tools/.analysis/<command>/<timestamp>/`.
- Emit `VERDICT/EXIT/ARTIFACT` lines. No stale hardcoded debt/fixed IDs.
- `lint`: PSScriptAnalyzer for `tools/**/*.ps1`; if no scripts found, emit clear SKIP/ PASS-no-scripts verdict (do not fail spuriously).
- `analyze`: build first, then `dotnet roslynator analyze`; gate parses warning/error diagnostics from log/SARIF.
- `audit`: NuGet vulnerable packages; optional gitleaks/osv-scanner when installed (skip cleanly when missing).

### T3 - Analyzer package/config baseline (Phase 1)
- Update `Directory.Packages.props` with analyzer versions (CPM) as `GlobalPackageReference`: Roslynator.Analyzers 5.1.0, Microsoft.CodeAnalysis.BannedApiAnalyzers 5.6.0 (Phase 1). Keep `PrivateAssets=all`.
- Update `Directory.Build.props` with explicit analysis/NuGetAudit props and `AdditionalFiles` for `BannedSymbols.txt`.
- Add `BannedSymbols.txt` (narrow: `System.Environment.GetEnvironmentVariables`; no SSH.NET symbol).
- Update `.editorconfig` with generated_code rules, tests/tools selective policy, and documented deferred Roslynator rules.

### T4 - Threading + Meziantou analyzers (Phase 2/3)
- Add Microsoft.VisualStudio.Threading.Analyzers 18.13.4 and Meziantou.Analyzer 3.0.359 (CPM GlobalPackageReference).
- Configure VSTHRD002/100/110 as warnings; scope VSTHRD111 as suggestion/selective.
- Start Meziantou with overlap suppressions/tuning; promote selected high-value rules.
- Fix only diagnostics caused by these rules in-scope.

### T5 - Debt register + ArchUnitNET smoke
- Add `docs/todo/todo-static-analysis.md` debt register.
- Add minimal ArchUnitNET boundary test (core engine must not depend on Avalonia control package) if low-noise/feasible; otherwise record explicit deferral in debt register/todo.

### T6 - Verification and cleanup
- Run full local gates. Fix errors until clean.
- Record outcomes in todo/plan notes.

## Risks

- Threading/Meziantou may surface noisy findings in engine code; tune by rule, not by blanket disable.
- Roslynator CLI exit code behavior requires log/SARIF parsing.
- XtermSharp.Net has no PowerShell scripts today; lint must not false-fail.
- Ported engine files under `src/XtermSharp.Net/**/*.cs` must keep formatting exceptions.

## Verification

```powershell
dotnet tool restore
pwsh -File tools/dev.ps1 build -Config Debug
pwsh -File tools/dev.ps1 test -Config Debug
pwsh -File tools/dev.ps1 format -Severity warn
pwsh -File tools/dev.ps1 analyze -AnalyzeMode Gate
pwsh -File tools/dev.ps1 lint -List
pwsh -File tools/dev.ps1 audit -List
pwsh -File tools/dev.ps1 check
```