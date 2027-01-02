# 0.2.46 Todo - SonarQube Cloud GitHub Actions CI integration

## Source work item

- Workspace project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/` (SonarQube local/CI/MCP evaluation).
- User request (2027-01-02): generate version files for implementing Sonar in XtermSharp.Net.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- XtermSharp.Net only. No product C# behavior changes.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.46-sonarqube-cloud-ci-integration.md`, `docs/project-prompts/0.2.46/plan.md`, `docs/project-prompts/0.2.46/todo.md`; record scope/decisions.
- [x] T2 - Disable Automatic Analysis prerequisite: disable Automatic Analysis for SonarCloud project `sokol-44_XtermSharp.Net` before first CI scanner run; record evidence (API/UI) in plan/todo.
- [x] T3 - Add Sonar CI job: update `.github/workflows/ci.yml` with additive `sonar-analysis` job (windows-latest, secretless OIDC, pinned SonarScanner for .NET 12.2.0 + pinned actions, `fetch-depth: 0`, Release build, `-f net10.0` tests + explicit WinForms tests, Coverlet Cobertura + TRX import, `sonar.qualitygate.wait=true`, fork PRs skipped, minimal permissions). Keep existing `build-test` matrix unchanged.
- [x] T4 - Live CI/Sonar verification: push/trigger CI; confirm GitHub Actions run green including `sonar-analysis`; confirm SonarCloud `sokol-44_XtermSharp.Net` shows CI analysis on `main` with quality gate status and imported coverage/tests. Fix only issues caused by this change and re-verify.
- [x] T5 - Docs/version/changelog/tag: update `CHANGELOG.md` for 0.2.46; record verification evidence; run required local verification; create lightweight tag `v0.2.46` on the last task commit after final verification is green.

## Verification

- [x] `dotnet build XtermSharp.Net.slnx -c Release` - PASS (2027-01-02, 0 warnings, 0 errors)
- [x] `dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0` - PASS (2027-01-02, Core 162, Skia 16, Avalonia 122; 0 failed)
- [x] `dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj -c Release --no-build` - PASS (2027-01-02, 131 passed, 0 failed)
- [x] `dotnet format --verify-no-changes --no-restore` - PASS (2027-01-02)
- [x] `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes` - PASS (2027-01-02)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` - PASS (2027-01-02, lint/build/format/analyze/quality-gate/quality-report/test=0, VERDICT PASS)
- [x] GitHub Actions CI green including `sonar-analysis`; SonarCloud quality gate computed for `sokol-44_XtermSharp.Net` `main` with coverage/tests imported.

## Outcome

- Status: complete (T1-T5 done; tag `v0.2.46` on final task commit).
- T2 evidence (2027-01-02): `sonar api post "/api/autoscan/activation?projectKey=sokol-44_XtermSharp.Net&enable=false"` returned no error; verification via `sonar api get "/api/navigation/component?component=sokol-44_XtermSharp.Net"` shows `"autoscanEnabled":false` for `sokol-44_XtermSharp.Net` (public, `sokol-44`).
- T4 evidence (2027-01-02): GitHub Actions CI run https://github.com/sokol-44/XtermSharp.Net/actions/runs/53287356180 (head `349dea1`) success: `sonar-analysis` (windows-latest) ✅, `Build & Test (ubuntu-latest)` ✅, `Build & Test (ubuntu-24.04-arm)` ✅, `Build & Test (windows-latest)` ✅. SonarCloud `sokol-44_XtermSharp.Net` (`main`) quality gate `OK`; measures: coverage 60.5, line 66.8, branch 50.2, tests 431, skipped 0, test_failures 0, test_errors 0, ncloc 11735.
- Notes: `.sonar-config.json` is already gitignored/linked locally (`891382b`). XtermSharp.Net hook/CRLF normalization remains deferred to a separate version (per source-project decision).

## Outcome

- Status: in progress (T1-T2 done).
- T2 evidence (2027-01-02): `sonar api post "/api/autoscan/activation?projectKey=sokol-44_XtermSharp.Net&enable=false"` returned no error; verification via `sonar api get "/api/navigation/component?component=sokol-44_XtermSharp.Net"` shows `"autoscanEnabled":false` for `sokol-44_XtermSharp.Net` (public, `sokol-44`).
- Notes: `.sonar-config.json` is already gitignored/linked locally (`891382b`). XtermSharp.Net hook/CRLF normalization remains deferred to a separate version (per source-project decision).
