# 0.2.47 Todo - SonarQube Cloud Analysis Report

## Source work item

- Workspace project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/` (SonarQube local/CI/MCP evaluation).
- User request (2027-01-02): generate version files for SonarQube Cloud analysis report for XtermSharp.Net.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- XtermSharp.Net only. No product C# behavior changes.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.47-sonarqube-report.md`, `docs/project-prompts/0.2.47/plan.md`, `docs/project-prompts/0.2.47/todo.md`; record scope/decisions.
- [x] T2 - Record sonar analysis results: document quality gate status (`OK`), measures (coverage 60.5, line 66.8, branch 50.2, tests 431, ncloc 11735), and CI run evidence.
- [x] T3 - Observations and recommendations: capture coverage/branch-coverage notes and follow-up items (coverage improvement, TRX import stability, Automatic Analysis state).
- [x] T4 - Docs/version/changelog/tag: update `CHANGELOG.md` for 0.2.47; record verification evidence; create lightweight tag `v0.2.47` on the last task commit after final verification is green.

## Verification

- [x] `dotnet build XtermSharp.Net.slnx -c Release` — PASS (2027-01-02, 0 warnings, 0 errors)
- [x] `dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0` — PASS (2027-01-02, Core 162, Skia 16, Avalonia 122; 0 failed)
- [x] `dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj -c Release --no-build` — PASS (2027-01-02, 131 passed, 0 failed)
- [x] `dotnet format --verify-no-changes --no-restore` — PASS (2027-01-02)
- [x] `pwsh -NoProfile -File tools/dev.ps1 check` — PASS (2027-01-02, lint/build/format/analyze/quality-gate/quality-report/test=0, VERDICT PASS)
- [x] GitHub Actions CI green including `sonar-analysis`; SonarCloud quality gate `OK` for `sokol-44_XtermSharp.Net` `main` with recorded measures.

## Outcome

- Status: complete (T1-T4 done; tag `v0.2.47` on final task commit).
- T2 evidence (2027-01-02): SonarCloud `sokol-44_XtermSharp.Net` (`main`) quality gate `OK`; measures: coverage 60.5, line_coverage 66.8, branch_coverage 50.2, tests 431, skipped_tests 0, test_failures 0, test_errors 0, ncloc 11735, uncovered_lines 2303.
- T3 observations: coverage 60.5% is reasonable for library scope; branch coverage 50.2% suggests room for branch-path test additions; no `SONAR_TOKEN` stored (secretless OIDC working). Quality gate passes with no failing conditions.
- T4 evidence: `CHANGELOG.md` updated with 0.2.47 entry; tag `v0.2.47` created on commit after final verification green.
