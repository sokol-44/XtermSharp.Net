# 0.2.46 Plan - SonarQube Cloud GitHub Actions CI integration

## Source work item

- Workspace project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/` (SonarQube local/CI/MCP evaluation). This version covers XtermSharp.Net GitHub Actions SonarCloud integration only.
- Prior same-source work: XtermSharp.Net `.sonar-config.json` gitignore/link done (commit `891382b`, pushed). CsSshClient.net 0.2.40 completed CI Sonar integration (reference pattern).

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- XtermSharp.Net only.
- Additive CI SonarQube Cloud job in `.github/workflows/ci.yml` + live verification.
- No C# product behavior changes.

## Overview

XtermSharp.Net has CI (`build-test` matrix on Ubuntu/Ubuntu ARM/Windows, Release build, `-f net10.0` tests + explicit Windows WinForms test, formatting gate, TRX artifacts) but no SonarQube analysis. This version adds an additive `sonar-analysis` job that wraps build/test with SonarScanner for .NET, uploads analysis to SonarQube Cloud (`sokol-44_XtermSharp.Net`), and waits for quality gate.

## Architecture / risk notes

- Local binding precondition: `.sonar-config.json` is local/gitignored and already exists for `sokol-44_XtermSharp.Net` (not committed). No code change required.
- CI job placement: separate `sonar` job (do not duplicate analysis across matrix legs). Keep existing `build-test` matrix unchanged.
- Runner: use `windows-latest` for the sonar job because the Windows-only WinForms test project (`net10.0-windows10.0.19041.0`) must run to provide complete test/coverage data; Linux cannot execute it.
- Scanner flow (Windows/pwsh or bash): `dotnet-sonarscanner begin` -> `dotnet restore XtermSharp.Net.slnx` -> `dotnet build XtermSharp.Net.slnx -c Release --no-restore` -> `dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0 --collect:"XPlat Code Coverage" --logger "trx;LogFileName=test-results.trx"` -> `dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj -c Release --no-build --collect:"XPlat Code Coverage" --logger "trx;LogFileName=winforms-test-results.trx"` -> `dotnet-sonarscanner end`.
- Scanner settings: `sonar.scanner.scanAll=false`; `sonar.cs.cobertura.reportsPaths="**/TestResults/**/coverage.cobertura.xml"`; `sonar.cs.vstest.reportsPaths="**/TestResults/**/*.trx"`; `sonar.qualitygate.wait=true`; coverage/exclusion paths adjusted for XtermSharp.Net layout (`tests/**`, `samples/**`, `benchmarks/**`, `tools/**`, generated files as needed).
- Auth/permissions: secretless OIDC via `SonarSource/sonarqube-auth-action` (SHA-pinned) with job permissions `contents: read`, `id-token: write`; skip fork PRs. No `SONAR_TOKEN` secret.
- Automatic Analysis must be disabled for `sokol-44_XtermSharp.Net` before the first CI scanner run (both modes cannot run together). Record the API/UI evidence.
- Risks: TRX/coverage path collisions (avoid shared `--results-directory`; keep per-project default TestResults). WinForms test may need Windows runner only (handled). Quality gate may fail on first import due new-code/coverage settings; record actual outcome and do not weaken gates silently.

## Phased tasks

- **T1 - Version prompt setup**: create spec/plan/todo for 0.2.46; record scope/decisions/verification. (done)
- **T2 - Disable Automatic Analysis (prereq)**: disable Automatic Analysis for `sokol-44_XtermSharp.Net` before CI scanner run; record evidence. (done)
- **T3 - Add Sonar CI job**: update `.github/workflows/ci.yml` with additive `sonar-analysis` job (windows-latest, OIDC, pinned scanner/actions, Release build, net10.0 + WinForms tests, coverage/TRX import, QG wait). Keep existing matrix unchanged. (done)
- **T4 - Live CI/Sonar verification**: push/trigger workflow; verify GitHub Actions green including sonar job; verify SonarCloud project `sokol-44_XtermSharp.Net` has analysis on `main`, quality gate status, and imported coverage/tests. Fix only issues caused by this change (e.g. path/import shell quirks) and re-verify. (done)
- **T5 - Docs/version/changelog/tag**: update `CHANGELOG.md` [Unreleased]/0.2.46 notes as appropriate, record evidence in plan/todo, run required local verification, create lightweight tag `v0.2.46` on the last task commit after final verification is green. (done)

## Verification commands

Run from `XtermSharp.Net/`:

```powershell
dotnet build XtermSharp.Net.slnx -c Release
dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0
dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj -c Release --no-build
dotnet format --verify-no-changes --no-restore
dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes
pwsh -NoProfile -File tools/dev.ps1 check
```

Live CI/Sonar verification:

- GitHub Actions run green (build-test matrix + sonar-analysis).
- SonarCloud `sokol-44_XtermSharp.Net` shows CI analysis on `main`, quality gate computed, coverage/tests imported.

## Dependencies / handoff

- Local CLI: `sonar.exe` 1.15.0 already installed/authenticated as `sokol-44`.
- SonarCloud project: `sokol-44_XtermSharp.Net` (existing, public, EU). `.sonar-config.json` local only.
- GitHub auth: secretless OIDC enabled/bound at org level (CsSshClient.net run proved it works).
- Reference implementation: `CsSshClient.net/.github/workflows/ci.yml` sonar job (commit `628edbd` / v0.2.40).
- Deferred (separate version): XtermSharp.Net hook/CRLF normalization + `tools/dev.ps1 install-hooks` + CRLF CI check.

## Outcome / source references

- Status: complete (T1-T5 done; tag `v0.2.46` on final task commit).
- T2 evidence (2027-01-02): Automatic Analysis disabled for `sokol-44_XtermSharp.Net` (`sonar api post /api/autoscan/activation?projectKey=sokol-44_XtermSharp.Net&enable=false`; verified `autoscanEnabled:false` via `/api/navigation/component?component=sokol-44_XtermSharp.Net`).
- T4 evidence (2027-01-02): GitHub Actions CI run https://github.com/sokol-44/XtermSharp.Net/actions/runs/53287356180 (head `349dea1`) success (`sonar-analysis` windows-latest + 3-OS build-test). SonarCloud `sokol-44_XtermSharp.Net` (`main`) QG `OK`; coverage 60.5, line 66.8, branch 50.2, tests 431, skipped 0, failures 0, errors 0, ncloc 11735. Local verification PASS: `dotnet build XtermSharp.Net.slnx -c Release`; `dotnet test ... -f net10.0` (Core 162, Skia 16, Avalonia 122); WinForms tests 131; `dotnet format --verify-no-changes --no-restore`; `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes`; `pwsh -NoProfile -File tools/dev.ps1 check` (lint/build/format/analyze/quality-gate/quality-report/test=0).
- Source project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/README.md` (workspace).
- Prior local binding commit: `891382b chore(sonar): ignore local CLI binding config` (XtermSharp.Net).
- Reference CsSshClient.net CI commit: `628edbd ci: preserve per-project test result files in Sonar job` / tag `v0.2.40`.
