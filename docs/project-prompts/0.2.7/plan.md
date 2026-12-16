# 0.2.7 - Glyph render comparison harness (XtermSharp.Net tests)

## Overview

Add an in-repo, deterministic glyph-render comparison harness in `XtermSharp.Net` tests (Avalonia/SkiaSharp), driven by work item `20261213-1215-glyph-rendering-comparison-harness`. The harness compares terminal-rendered glyph pixels/cell state against deterministic fixtures and structural invariants, producing agent-readable JSON and human-readable ASCII diagnostics.

Source of truth:
- `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/` (main work item)
- `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/implementation-choices.md` (selected choices)
- `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/report-schema.md` (draft report schema)
- `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/top-repo-todo.md` (top-repo tooling status)
- Existing test base: `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs`

## Scope

- Only scope of this version: work item `20261213-1215` XtermSharp.Net test-side comparator/invariants/harness. No unrelated fixes/features.
- In scope:
  - Test helpers/comparator for structural glyph invariants (3A) and normalized ink-pixel diff (3C).
  - Grid/cell-state assertions (3B) where fixture shape allows.
  - Secondary perceptual hash on normalized ink mask (3D) after structural gates.
  - Deterministic fixtures (6A/6B) and fixture loading helpers.
  - JSON + human text/ASCII diagnostics (5A/5B), artifacts on failure (5C) under gitignored path.
  - Pinned font/metrics normalization controls (4A-F) in tests.
- Out of scope:
  - CsSshClient.net Desktop harness/tests/dev command wiring.
  - Top-repo external tool installation/maintenance beyond consuming existing fixtures.
  - Terminal engine/control behavior changes unrelated to a concrete failing invariant proven by this harness.
  - Raw PNG byte/hash equality across OS/rasterizers.

## Architecture / risk notes

- Buffer/cell state is source of truth before pixel assertions (avoid false positives from render timing/metrics mismatch).
- Existing `GlyphRenderTests` already has headless capture + `GlyphCompare` primitives; extend/refactor carefully without changing unrelated behavior.
- Cross-OS rendering differs (DirectWrite/FreeType/hinting); use structural + normalized ink metrics, not exact pixels.
- Font-size metric normalization must treat PuTTY as points (`dip = pt * 96 / 72`) when comparing against PuTTY evidence.
- Do not use live rig banner strings; use deterministic v3 payload/slices.

## Task List

### Phase 1: Test scaffolding / comparator API

- [ ] Add/organize comparator helper types in `XtermSharp.Net.Avalonia.Tests` (result model, JSON/text report, invariant checks).
- [ ] Keep existing `GlyphCompare` usable; extend for normalized luminance-mask/ink-bbox diff metrics (3C).
- [ ] Add structural invariant checks (3A): missing glyph/fallback resolution, zero ink for space/null, non-zero ink for printable, CJK width/spacer.
- [ ] Add optional perceptual hash (3D) computed from normalized ink mask.

### Phase 2: Deterministic fixtures

- [ ] Pin font for tests (`FSEX301.ttf` / existing bundled test font strategy) with explicit path or `avares://`.
- [ ] Add minimal per-class fixtures (6A): box drawing, block elements, braille, CJK, combining, ASCII.
- [ ] Add v3-derived slice fixtures (6B) from top-repo generator output or committed deterministic text fixtures (small).
- [ ] Add fixture loader/metadata (id, class, expected invariants).

### Phase 3: Harness tests / diagnostics

- [ ] Add tests that emit JSON summary + human ASCII diff on failure (5A/5B).
- [ ] Save failure artifacts (actual/ref/diff/report/grid json as applicable) under gitignored `artifacts/` or `tools/.analysis/`-equivalent test output path.
- [ ] Add grid-state assertions for selected fixtures (3B) where stable.

### Phase 4: Verification / handoff

- [ ] `dotnet build XtermSharp.Net.slnx -c Debug` passes.
- [ ] Targeted Avalonia glyph harness tests pass on Windows.
- [ ] Record Linux-rig follow-up command(s) in notes (no claim of pass until run).
- [ ] Update this plan/todo with outcomes and any deviations.

## Verification

From `XtermSharp.Net/`:

```powershell
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~Glyph"
```

## Dependencies / handoff

- Top-repo deterministic fixture generators: `tools/glyph-harness/extract-lorem-v3-sections.mjs`, `capture-lorem-v3.ps1`, `export-xterm-grid.mjs`.
- Work-item schema: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/report-schema.md`.
- CsSshClient.net follow-up is out of scope for this version (7C later).

## Outcome

- Version structure created (`0.2.7-glyph-render-comparison-harness.md`, `0.2.7/plan.md`, `0.2.7/todo.md`, `0.2.7/implementation-questions-choices.md`).
- Harness scaffolding added in `XtermSharp.Net.Avalonia.Tests`:
  - `GlyphHarness.cs` - normalized ink metrics (luminance mask, ink bbox, mask diff %, luminance delta histogram), ASCII diff/profile, JSON line + human summary, `GradientHash16x16` + Hamming distance (3D secondary), repo-font resolver.
  - `GlyphFixtures.cs` - deterministic fixture metadata (`GlyphFixture`) + 6A minimal per-class fixtures + 6B v3-derived slices (no rig banner strings).
  - `GlyphHarnessTests.cs` - 6 deterministic tests: space no-ink, ASCII determinism+hash, basic box drawing, FSEX301 glyph resolution/missing-CJK expectation, CJK width=2+spacer buffer invariant, fixture-loop structural first-cell ink invariants.
- Verification (Windows): `dotnet build XtermSharp.Net.slnx -c Debug` PASS; `dotnet test ... --filter FullyQualifiedName~GlyphHarnessTests` PASS (net8.0+net10.0, 11/11).
- Verification (Linux rig, 2026-12-16, `pwshdotnet@192.168.0.12`, Debian 6.12.111+deb13-amd64, dotnet 10.0.404): temp copy of `~/SharpNet-Terminal-sshClient/XtermSharp.Net` + local changed test files copied in; same filtered command PASS (net8.0+net10.0, 11/11). MinVer warnings expected (temp copy not a git workdir).
- Notes: FSEX301 has box/block/braille/heart(BMP) glyph IDs (verified by test); CJK kana/han and U+1F600 emoji missing in FSEX301 (expected). Added skip-safe C# loader for top-repo generated v3 section fixtures (`GlyphFixtures.TryLoadV3SectionFixtures`) and braille per-class fixture. Added skip-safe 6C full-payload smoke test (`V3FullPayload_WhenPresent_RendersAndBufferContainsMarkers`).
- Remaining: none for this scoped 0.2.7 harness pass (future: more class fixtures/fonts, deeper 6C replay, CI integration).
