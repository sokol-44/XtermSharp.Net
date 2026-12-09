# Contributing to XtermSharp.Net

Thanks for taking the time to contribute. This document covers the local
workflow, the quality gates a change has to pass, and the one rule that is
specific to this repository: **upstream code stays attributable**.

## Code of conduct

Participation is governed by [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md). Report
unacceptable behaviour privately to the maintainer listed there.

## Before you start

- Use **.NET 10 SDK** (10.0.404 or newer). It can build and test both `net8.0`
  and `net10.0` targets; a separate .NET 8 SDK is not required.
- Open an issue before starting non-trivial work (new escape sequences, API
  changes, dependency changes) so the design can be agreed before the diff
  exists.
- Security problems do **not** go through issues — see [SECURITY.md](SECURITY.md).

## Repository layout

| Path | Contents |
| --- | --- |
| `src/XtermSharp.Net/` | Headless engine (no UI, no Avalonia, no SkiaSharp) |
| `src/XtermSharp.Net.Avalonia/` | Avalonia control, bridge, key mapping, fonts |
| `tests/XtermSharp.Net.Tests/` | Engine unit, conformance, robustness tests |
| `tests/XtermSharp.Net.Avalonia.Tests/` | Headless Skia rendering and control tests |
| `samples/` | Minimal consumer demos |
| `tools/` | Developer tooling (fuzz harness, scripts) |
| `docs/` | Architecture, compatibility matrix, import history |

Dependency direction is strictly `Avalonia` → `Net` → BCL + `NStack.Core`.
The headless package must not gain a UI dependency.

## Build and test

```bash
dotnet restore XtermSharp.Net.slnx
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test XtermSharp.Net.slnx
```

Useful targeted commands:

```bash
# One project, both target frameworks
dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj

# One test
dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj \
  --filter FullyQualifiedName~EscapeSequence

# Formatting gate (CI runs the same command)
dotnet format XtermSharp.Net.slnx --verify-no-changes
```

Warnings are errors (`TreatWarningsAsErrors=true`); a change that introduces a
warning is not mergeable. Do not add suppressions for new code — fix the cause
or, for genuinely intentional cases, add a narrowly scoped `#pragma` with a
comment.

## Changing engine code

The bodies under `src/XtermSharp.Net/` descend from `migueldeicaza/XtermSharp`
(see `NOTICE`). Keep them attributable:

- Keep the upstream tab indentation and formatting inside vendored bodies; the
  repository `.editorconfig` encodes this per path.
- Prefer additive, documented changes over mechanical rewrites. A behavioural
  change must be justified in the PR description and covered by a test.
- New or heavily rewritten files may opt into nullable reference types with
  `#nullable enable`; do not blanket-annotate vendored bodies. Every vendored
  file therefore starts with a `#nullable disable` line that points at this
  section — drop that line only when you annotate the whole file.
- Public API changes require an entry in `PublicAPI.Unshipped.txt` (the
  `RS0016`/`RS0017` analyzers enforce it) and a note in the PR description, since
  the packages are SemVer-versioned. Oblivious (pre-nullable) symbols carry the
  `~` prefix in that file. `RS0041` is disabled on purpose until the vendored
  bodies are annotated; `InternalAPI.*.txt` is wired but not yet enforced by
  `PublicApiAnalyzers` (see `docs/verification/task5-api-surface.md`).
- Never silently change `TerminalOptions` defaults: they are part of the
  package contract.

## Tests

Every behavioural change needs a test. Prefer table-driven tests that feed a
byte sequence and assert grid cells, cursor state or emitted responses — that is
how the conformance suite works:

- `tests/XtermSharp.Net.Tests/` for engine semantics (VT100/VT220/xterm,
  charset handling, scrolling, editing, reports, colour).
- Bound/robustness tests for anything that consumes a count, a coordinate or an
  unbounded payload: the parser must clamp, not throw.
- If a fuzz finding is fixed, commit the minimized input under the corpus
  fixtures and add a replay test. Fixes without a regression test are rejected.
- Avalonia rendering assertions belong in `tests/XtermSharp.Net.Avalonia.Tests/`
  and must run headless (Skia, `UseHeadlessDrawing = false`).

## Commits and pull requests

- One logical change per pull request; keep unrelated refactors out.
- Commit messages: short imperative subject, body explains *why* the change is
  needed and what it affects. Reference issues with `Fixes #123`.
- A pull request is expected to state: what changed, why, which tests cover it,
  and whether the public API or terminal behaviour changed.
- CI must be green on Ubuntu, Windows and macOS before merge.

## Releasing (maintainers)

Releases are tag-driven and automated:

1. Update `CHANGELOG.md` (move entries from `[Unreleased]` into the new version).
2. Merge to `main`.
3. Tag the merge commit: `git tag v0.1.0 && git push origin v0.1.0`.
4. The `release.yml` workflow packs both packages, verifies the artifacts,
   publishes to NuGet.org via Trusted Publishing, and creates the GitHub
   Release.

MinVer derives the package version from the tag, so no version file is edited by
hand.

## Documentation

- User-facing behaviour (key mappings, options, supported sequences) belongs in
  `README.md` and `docs/terminal-compatibility.md`.
- Architectural decisions belong in `docs/architecture.md` with the trade-off
  spelled out, not just the mechanism.
- If you change a documented default or supported sequence, update the docs in
  the same pull request.

## License of contributions

By submitting a pull request you agree that your contribution is licensed under
the MIT License of this repository (`LICENSE`), and that it can be distributed
under the upstream MIT terms recorded in `NOTICE`.
