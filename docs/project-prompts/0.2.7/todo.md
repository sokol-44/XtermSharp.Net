# 0.2.7 - Glyph render comparison harness (XtermSharp.Net tests) TODO

## Source / scope

- [x] Source work item: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/`.
- [x] Scope confirmed: this work item (XtermSharp.Net test-side harness/comparator/invariants) is the only scope of this version. No unrelated fixes/features.

## Phase 1: Test scaffolding / comparator API

- [x] Add initial comparator/report helper (`tests/XtermSharp.Net.Avalonia.Tests/GlyphHarness.cs`) with JSON line + human ASCII/ink summary and normalized ink-diff metrics.
- [x] Extend comparison capability (sibling helper) for normalized luminance-mask/ink-bbox metrics (3C basic: bbox, mask diff, match %, luminance delta histogram).
- [x] Implement initial structural invariant checks (3A partial): FSEX glyph resolution present/missing expectations, space/no-ink render, CJK width=2 + spacer width=0/code=0 buffer invariant.
- [x] Implement secondary perceptual hash over normalized ink mask (3D basic): `GradientHash16x16` + Hamming distance, used in determinism smoke test.

## Phase 2: Deterministic fixtures

- [x] Pin test font(s) with explicit repo path for structural checks (`src/XtermSharp.Net.Avalonia/Assets/FSEX301.ttf`); coverage limits documented in tests/notes (no CJK/braille/Thai/Hebrew).
- [x] Add minimal per-class fixtures (6A) (`GlyphFixtures.MinimalPerClass`).
- [x] Add v3-derived slice fixtures (6B) (`GlyphFixtures.V3Slices`, deterministic strings; no rig banner strings).
- [x] Add fixture loader/metadata (`GlyphFixture` record + fixture lists).

## Phase 3: Harness tests / diagnostics

- [x] Add initial smoke tests emitting JSON summary + human summary on failure (5A/5B partial): `GlyphHarnessTests.cs` (space no-ink, ASCII determinism+hash, basic box drawing, FSEX glyph resolution/missing-CJK, CJK width/spacer).
- [x] Save failure artifacts under gitignored path (5C partial): `artifacts/glyph-harness/` on failure.
- [ ] Add grid-state assertions for selected fixtures (3B).

## Phase 4: Verification / handoff

- [x] `dotnet build XtermSharp.Net.slnx -c Debug` (pass, 0 warnings/0 errors)
- [x] Targeted glyph harness tests pass on Windows (`--filter FullyQualifiedName~GlyphHarnessTests`, net8.0+net10.0: 11 passed, 0 failed).
- [x] Linux-rig run evidence (2026-12-16, `pwshdotnet@192.168.0.12`, Debian 6.12.111+deb13-amd64, dotnet 10.0.404): temp copy of `~/SharpNet-Terminal-sshClient/XtermSharp.Net` with local `GlyphHarness*.cs`/`GlyphFixtures.cs` copied in; `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GlyphHarnessTests"` PASS (net8.0+net10.0, 11/11). MinVer warnings expected (temp copy not a git workdir).
- [x] Plan/todo updated with outcomes.

## Notes

- [x] Emoji coverage recorded as structural font expectation: FSEX301 has BMP heart (`U+2764`), lacks `U+1F600` emoji (no dedicated emoji render fixture added; pinned-font limitation).
- [x] Linux-rig run evidence captured (temp copy + local test files).

## Out of scope

- [ ] No CsSshClient.net Desktop harness/dev-command wiring.
- [ ] No unrelated engine/control behavior changes.