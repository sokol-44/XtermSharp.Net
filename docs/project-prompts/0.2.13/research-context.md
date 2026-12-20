# Research context (copied) - 1215 selected next pass for XtermSharp.Net 0.2.13

Source: top-repo work item `docs/projects/20261213-1215-glyph-rendering-comparison-harness/` (1215). Copied here so the version folder is self-contained.

## Agreed scope (2026-12-20, option 2)

Selected next pass (best ROI):
- **#3 Differential comparison harness (xterm.js grid)**: compare XtermSharp cell-grid output against `@xterm/headless` grid snapshots for selected fixtures. Top-repo export/compare tooling exists; XtermSharp-side grid JSON export is missing.
- **#1 Selected F09-F12/F17/F18 structural/grid assertions**: deterministic structural/grid assertions for high-value classes; no pixel-perfect shaping goldens.

Deferred: reference oracle, richer 5A/5B report schema in code, Desktop harness polish, SIL OFL avares font bundle / dispatcher frame pump (unless needed), visual golden harness.

## Top-repo tooling contract (already available)

- `tools/glyph-harness/export-xterm-grid.mjs` exports xterm.js grid JSON:
  - `schemaVersion: 1`, `source: "@xterm/headless"`, `cols`, `rows`, `cursorX`, `cursorY`, `viewportY`, `baseY`, `length`, `lines[]`
  - line: `{ row, isWrapped, cells[] }`
  - cell: `{ c, chars, width, fgMode, fg, bgMode, bg, flags }`
- `tools/glyph-harness/compare-grids.mjs` compares expected vs actual JSON and reports first mismatch (`row/col/field/expected/actual`) + summary JSON; exit 0 match / 1 mismatch / 2 setup error.
- `tools/glyph-harness/compare-grid-fixture.ps1` runs fixture -> expected xterm export -> compare(actual).

XtermSharp export should be compatible with this shape (minimum: cols/rows/lines/cells/chars/width + isWrapped; cursor/fg/bg/flags recommended).

## Fixture classes (from 1215 matrix)

- **F09 Japanese kana/kanji:** fallback resolves; wcwidth=2; spacer cell. Prior evidence: missing in old CsSshClient capture.
- **F10 Thai:** combining attach; no blank gaps. Policy-sensitive; PuTTY not authoritative for shaping.
- **F11 Mongolian traditional (U+1800-U+18AF):** fallback resolves; layout policy documented.
- **F12 Cherokee (U+13A0-U+13FF):** glyph present.
- **F17 Combining/wcwidth:** cursor advance == wcwidth; no overlap/leak.
- **F18 Font fallback chain:** deterministic fallback or explicit missing-glyph marker (never silent blank corruption unless spec).

## Policy

- No rig/host-specific banner strings as fixtures.
- Deterministic, OS-stable assertions first (buffer/grid/invariants).
- Font-size metric normalization: PuTTY points vs Avalonia DIPs (`dip = pt * 96 / 72`) when relevant.
