# 0.2.13 - Glyph grid compare + selected F09-F12/F17/F18 assertions (1215)

## Overview

Deliver the XtermSharp.Net side of the agreed 1215 next pass (2026-12-20, option 2): grid JSON export compatible with top-repo comparer, plus selected F09-F12/F17/F18 structural/grid assertions.

Source work item: `20261213-1215-glyph-rendering-comparison-harness` (context copied in `research-context.md`).

## Scope

- Only scope of this version: work item `20261213-1215` selected XtermSharp.Net follow-up (grid compare support + F09-F12/F17/F18 structural/grid assertions). No unrelated fixes/features.
- In scope:
  - Test/helper to export Terminal buffer grid as JSON compatible with top-repo `compare-grids.mjs` (minimal fields: `schemaVersion, source, cols, rows, cursorX, cursorY, lines[].{row,isWrapped,cells[].{c,chars,width,fgMode,fg,bgMode,bg,flags}}`).
  - Deterministic F09/F10/F11/F12/F17/F18 structural/grid assertions.
  - Small focused fixes only if a concrete failing invariant proves a real bug (minimal + regression test).
- Out of scope:
  - Reference renderer/oracle (deferred).
  - Richer 5A/5B report schema expansion (deferred).
  - CsSshClient.Net Desktop harness polish (deferred).
  - SIL OFL avares font bundling / dispatcher pump (deferred unless needed to deflake).
  - Visual golden harness.
  - Pixel-perfect shaping goldens for Thai/Arabic/Hebrew.

## Architecture / risk notes

- Buffer is source of truth for grid semantics (chars/width/wrap/attrs). Prefer buffer assertions over pixels for F17/F18/F09 width+spacer.
- `Terminal.Buffer`/`BufferLine`/`CharData` are internal but visible to `XtermSharp.Net.Avalonia.Tests` (InternalsVisibleTo).
- Font fallback is host-dependent for missing glyphs. For F11/F12/F18 prefer policy assertions (width/cell preserved, no crash, explicit missing-glyph/space behavior as currently defined) and avoid asserting "glyph pixels exist" unless a pinned font is used.
- Thai (F10) shaping/combining behavior is engine/font dependent; assert deterministic buffer/grid invariants (cells present, no crash, width/placement policy) rather than pixel shape.
- Keep exported JSON stable and minimal; top-repo comparer is tolerant but contract should be documented.

## Task List

### T1 - Grid JSON export helper (WP1 support)

- [ ] Add test helper that exports `Terminal` active buffer viewport (or selected range) to JSON matching top-repo comparer shape.
- [ ] Include minimal required fields (`chars,width,fg/bg(+modes where available),flags,isWrapped,cursor`).
- [ ] Add a focused smoke test that writes known text and asserts exported JSON contains expected rows/cells.

### T2 - F09/F12/F17/F18 structural/grid assertions (WP2)

- [ ] F09 CJK: deterministic wide char fixture (e.g. `あ` / `漢`) asserts width=2 + spacer cell + stable grid chars.
- [ ] F12 Cherokee: deterministic codepoint fixture (e.g. `Ꭰ`) asserts cell presence/width policy (no crash/blank-width corruption).
- [ ] F17 combining/wcwidth: combining mark sequence asserts buffer advance/width policy (no overlap/leak, deterministic cell content).
- [ ] F18 fallback chain/policy: missing-or-fallback codepoint case asserts explicit deterministic behavior (no corruption; cell width/char policy recorded).

### T3 - F10/F11 policy assertions + verification

- [ ] F10 Thai: deterministic fixture asserts structural policy (no crash, deterministic cell sequence/width policy; no pixel shaping golden).
- [ ] F11 Mongolian: deterministic fixture asserts structural/policy behavior (no crash, width/cell policy recorded).
- [ ] Run targeted glyph harness tests.
- [ ] Run full solution tests if feasible; record result.

## Verification

From `XtermSharp.Net/`:

```powershell
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GlyphHarnessTests"
dotnet test XtermSharp.Net.slnx -c Debug
```

## Dependencies / handoff

- Top-repo comparer ready: `tools/glyph-harness/compare-grids.mjs`, `compare-grids.ps1`, `compare-grid-fixture.ps1` (shape-compatible contract).
- CsSshClient.net follow-up: none in this version; only if Desktop-only mismatch appears.

## Outcome

- Version structure created (`0.2.13-glyph-grid-compare-selected-1215.md`, `0.2.13/plan.md`, `0.2.13/todo.md`, `0.2.13/research-context.md`).
- T1: `GridExport` helper + `GridExportTests` added; comparer-compatible grid JSON export verified (net8.0+net10.0).
- T2: selected F09-F12/F17/F18 (+F10/F11) structural/grid assertions added (`SelectedGlyphFixtureTests`). Concrete bug found and fixed: combining marks corrupted base codepoint via numeric addition in `InputHandler.cs`; fix keeps base char intact (single-Rune model limitation noted).
- T3 verification (2026-12-20, final):
  - `dotnet build XtermSharp.Net.slnx -c Debug` PASS.
  - `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GlyphHarnessTests"` PASS (net8.0+net10.0, 11/11).
  - `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter "FullyQualifiedName~GridExportTests|FullyQualifiedName~SelectedGlyphFixtureTests"` PASS (net8.0+net10.0, 7/7).
  - `dotnet test XtermSharp.Net.slnx -c Debug` PASS (net8.0+net10.0: Skia.Tests 14/14, Avalonia.Tests 122/122; 272/272 overall).
  - No remaining errors; version ready for tag.
