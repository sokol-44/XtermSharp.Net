# 0.2.33 Fuzz nightly failure baseline

Analysis date: 2026-12-26
Repository: `sokol-44/XtermSharp.Net`
Workflow: `Fuzz (nightly seed replay)` (`.github/workflows/fuzz-nightly.yml`)

## Failed runs

| # | Run ID | Date (UTC) | Commit | Conclusion |
|---|---|---|---|---|
| 13 | `51303319645` | 2026-12-23 09:56 | `c482be90` | SUCCESS |
| 14 | `51564059318` | 2026-12-24 | `c83a05d` | FAILED |
| 15 | `51770488463` | 2026-12-25 | `efb4e33` | FAILED |
| 16 | `51931060458` | 2026-12-26 | `efb4e33` | FAILED |

All failures occur in step `Build fuzz harness` on `ubuntu-latest` (runner image `ubuntu-26.04`, `actions/setup-dotnet` with SDK `10.0.404` and .NET 8.0 runtime):

```text
dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release
194 Error(s), 0 Warning(s)
error IDE0055: Fix formatting (https://learn.microsoft.com/dotnet/fundamentals/code-analysis/style-rules/ide0055)
Process completed with exit code 1
```

Error distribution (identical in all 3 runs):

- `tools/XtermSharp.Net.Fuzz/Program.cs`: 7 `IDE0055` (lines 24–30)
- `tools/XtermSharp.Net.Fuzz/TerminalTarget.cs`: 187 `IDE0055` (lines 175–237 concentrated, plus other tab-indented lines)

No other diagnostic IDs, no compilation errors, and no analyzer warnings were reported. The `Replay committed fuzz corpus seeds` step was never reached.

## Root cause

1. `.editorconfig` (`[*]`): `indent_style = space`, `indent_size = 4`, `end_of_line = lf`, `charset = utf-8`.
2. The two Fuzz harness C# files were authored with tab indentation (`Program.cs`: 9 tabs; `TerminalTarget.cs`: 366 tabs) and were missed by the formatting normalization in `98aacb5` (0.2.0 T11), because `tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj` is intentionally **not** in `XtermSharp.Net.slnx`. CI's `dotnet format --verify-no-changes --no-restore` (`.github/workflows/ci.yml`) and `tools/dev.ps1 format` are solution-scoped and never inspect the Fuzz project.
3. `3931bd6` (0.2.30 T5) added `dotnet_diagnostic.IDE0055.severity = warning` to `.editorconfig`. Combined with `Directory.Build.props` (`EnforceCodeStyleInBuild=true`, `TreatWarningsAsErrors=true`, `CodeAnalysisTreatWarningsAsErrors=true`), tab indentation became a build-breaking error for any build of the Fuzz project.
4. Last green nightly `#13` ran before `3931bd6`; `#14` was the first nightly after it. This is a formatting-gate exposure of pre-existing whitespace, not a platform-specific Linux runner issue, not a SharpFuzz/corpus regression.

## Local reproduction (Windows, 2026-12-26, commit `efb4e33`)

- `dotnet build tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj -c Release -v q` -> failed with **194 unique `IDE0055` diagnostics**, matching the CI breakdown exactly.
- `dotnet format whitespace tools/XtermSharp.Net.Fuzz/XtermSharp.Net.Fuzz.csproj --verify-no-changes --no-restore` -> `error WHITESPACE` diagnostics at the same locations (tabs expected to be replaced by 4 spaces).
- `dotnet format --verify-no-changes --no-restore` on `XtermSharp.Net.slnx` -> passes (proves the solution-scoped gate misses the standalone Fuzz project).

## Impact

- Nightly Fuzz seed replay is blocked, so committed crash/corpus seeds have not been replayed since 2026-12-23.
- Shipped packages and solution CI are unaffected (`XtermSharp.Net.slnx` does not include the Fuzz harness).
