# 0.2.33 Implementation questions & choices

## D1 — How to prevent the standalone Fuzz project from drifting out of formatting gates again?

- Context: `tools/XtermSharp.Net.Fuzz` is deliberately outside `XtermSharp.Net.slnx`, so solution-scoped `dotnet format` and `tools/dev.ps1 check` never check it. `IDE0055` already fails its Release build (nightly), but only the nightly job builds it.
- Options:
  1. Add an explicit `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes --no-restore` check to the Linux formatting gate in `.github/workflows/ci.yml` (and optionally to `tools/dev.ps1`), keeping the harness out of the solution.
  2. Add the Fuzz project to `XtermSharp.Net.slnx` so the existing gates cover it.
  3. Rely solely on the nightly `IDE0055` build failure and make no gate change.
- Recommendation/impact: Option 1 — catches drift on every push/PR on Linux and local `dev.ps1` runs, without coupling the SharpFuzz/libFuzzer harness to shipped solution builds.
- Selected: [x] Option 1
- Comment/Reason: Preserves the deliberate solution exclusion documented in `XtermSharp.Net.Fuzz.csproj`; no new dependency enters the shipped build/test graph, and `IDE0055` remains the cross-OS backstop.

## D2 — How to apply the formatting fix?

- Context: 194 `IDE0055` diagnostics across `Program.cs` and `TerminalTarget.cs`, all from tab indentation versus `.editorconfig` 4-space indentation.
- Options:
  1. Run scoped `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` (only that project's two C# files) and verify `git diff -w` is empty.
  2. Manually replace tabs in the two files.
  3. Run a repo-wide `dotnet format` pass.
- Recommendation/impact: Option 1 — authoritative formatter output, minimal diff, no unrelated churn.
- Selected: [x] Option 1
- Comment/Reason: Matches the 0.2.30 T2 precedent (scoped formatter run + `git diff -w` empty proof of whitespace-only change); option 3 risks unrelated formatting changes outside this version's scope.
