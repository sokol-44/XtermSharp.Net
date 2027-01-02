# 0.2.46 Todo - SonarQube Cloud GitHub Actions CI integration

## Source work item

- Workspace project: `docs/projects/20270101-1833-sonar-local-and-github-ci-integration/` (SonarQube local/CI/MCP evaluation).
- User request (2027-01-02): generate version files for implementing Sonar in XtermSharp.Net.

## Scope (mandatory)

- **This source work item is the only scope of this version (no unrelated fixes/features).**
- XtermSharp.Net only. No product C# behavior changes.

## Tasks

- [x] T1 - Version prompt setup: create `docs/project-prompts/0.2.46-sonarqube-cloud-ci-integration.md`, `docs/project-prompts/0.2.46/plan.md`, `docs/project-prompts/0.2.46/todo.md`; record scope/decisions.
- [ ] T2 - Disable Automatic Analysis prerequisite: disable Automatic Analysis for SonarCloud project `sokol-44_XtermSharp.Net` before first CI scanner run; record evidence (API/UI) in plan/todo.
- [ ] T3 - Add Sonar CI job: update `.github/workflows/ci.yml` with additive `sonar-analysis` job (windows-latest, secretless OIDC, pinned SonarScanner for .NET 12.2.0 + pinned actions, `fetch-depth: 0`, Release build, `-f net10.0` tests + explicit WinForms tests, Coverlet Cobertura + TRX import, `sonar.qualitygate.wait=true`, fork PRs skipped, minimal permissions). Keep existing `build-test` matrix unchanged.
- [ ] T4 - Live CI/Sonar verification: push/trigger CI; confirm GitHub Actions run green including `sonar-analysis`; confirm SonarCloud `sokol-44_XtermSharp.Net` shows CI analysis on `main` with quality gate status and imported coverage/tests. Fix only issues caused by this change and re-verify.
- [ ] T5 - Docs/version/changelog/tag: update `CHANGELOG.md` for 0.2.46; record verification evidence; run required local verification; create lightweight tag `v0.2.46` on the last task commit after final verification is green.

## Verification

- [ ] `dotnet build XtermSharp.Net.slnx -c Release` - PASS
- [ ] `dotnet test XtermSharp.Net.slnx -c Release --no-build -f net10.0` - PASS
- [ ] `dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj -c Release --no-build` - PASS (Windows)
- [ ] `dotnet format --verify-no-changes --no-restore` - PASS
- [ ] `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes` - PASS
- [ ] `pwsh -NoProfile -File tools/dev.ps1 check` - PASS
- [ ] GitHub Actions CI green including `sonar-analysis`; SonarCloud quality gate computed for `sokol-44_XtermSharp.Net` `main` with coverage/tests imported.

## Outcome

- Status: planned (docs created 2027-01-02; implementation not started).
- Notes: `.sonar-config.json` is already gitignored/linked locally (`891382b`). XtermSharp.Net hook/CRLF normalization remains deferred to a separate version (per source-project decision). Automatic Analysis for `sokol-44_XtermSharp.Net` is currently enabled and must be disabled before T3/T4 CI scanner runs.
