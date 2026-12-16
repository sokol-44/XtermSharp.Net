# 0.2.6 - Glyph test capture metrics fix (CI)

## Overview

Fix a deterministic CI failure in `XtermSharp.Net.Avalonia.Tests.GlyphRenderTests.Space_RendersNoInkMask` reported after the 0.2.5 release. The test expected 0 lit pixels for rendered spaces but observed 3 lit pixels (cursor-color anti-aliased bleed) on GitHub Actions Linux and reproducibly on Windows (net10.0; net8.0 could pass depending on resolved cell metrics).

Source of truth:
- User-reported GitHub Actions failure (this conversation): `Space_RendersNoInkMask` failed with `Expected: 0 Actual: 3` on both net8.0 and net10.0 Linux runners.
- Local reproduction (Windows, Release, net10.0): 3 lit pixels at `(27,17),(28,17),(29,17) rgb=123,123,122`, while cursor ended at buffer `(col=3,row=1)`.

## Scope

- Only scope of this version: this CI failure (glyph test capture/measurement causing false positive). No unrelated fixes/features.
- In scope:
  - Isolate root cause of the 3 lit pixels.
  - Fix the test/helper so it measures the actual rendered cell area.
  - Verify the failing test passes on net8.0 and net10.0.
- Out of scope:
  - Engine/control rendering behavior changes.
  - New glyph comparison features (tracked under 1215 work item).
  - CI workflow changes.

## Root cause

`GlyphRenderTests.CaptureText` computed cell size as `ceil(windowWidth / cols)` / `ceil(windowHeight / rows)`. `TerminalControl` computes cols/rows as `floor(windowSize / actualCellSize)` where `actualCellSize` is the font-derived ceiled cell metric (integer-valued). The `ceil(window/cols)` formula overshoots by 1px when there is gutter (e.g. actual 9x17, computed 10x18 for 640x240 / 71x14). The inspected region then bled into the adjacent cell/row. After `"   \n"` the block cursor sits at row 1, col 3 (pixel 27,17 with 9x17 cells), so its top-left 3x1 pixels leaked into the inspected row-0/cols-0..2 area.

## Fix

- `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs`: compute capture cell metrics with `Floor(windowSize / cols|rows)` to match the actual rendered cell size used by `TerminalControl`.

## Verification

- `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Release --filter "Space_RendersNoInkMask"` passes (net8.0 + net10.0).

## Outcome

- Fixed the measurement mismatch in `CaptureText`; `Space_RendersNoInkMask` passes locally on net8.0 and net10.0.
