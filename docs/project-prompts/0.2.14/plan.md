# Plan - 0.2.14 Arm64 CI/CD builds

## Source / scope

- Source: user request (2026-12-22) + `docs/project-prompts/0.2.14-arm64-ci-cd.md`.
- Scope: this version only. Add Linux arm64 to XtermSharp.Net CI builds (no unrelated fixes/features).

## Tasks

- T1: Add `ubuntu-24.04-arm` to CI matrix (`.github/workflows/ci.yml`) so build/test runs on Linux arm64 natively; keep existing x64 jobs unchanged.
- T2: Verify locally (build/test sanity), push branch, trigger CI via `gh`, record run results.

## Verification

- `dotnet build XtermSharp.Net.slnx -c Release`
- `dotnet test XtermSharp.Net.slnx -c Release --no-build`
- `gh workflow run CI --ref <branch>` / `gh run watch` evidence

## Risks

- `ubuntu-24.04-arm` runner availability/queue time.
- .NET SDK/setup-dotnet behavior on arm64.
