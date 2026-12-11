# Deep research question: XtermSharp.Net.Avalonia stale glyph remnants after resize/reflow (render-side) while keeping 256-color correct

## Audience / context
You are helping debug a .NET terminal emulator stack. The target reader knows nothing about this project. This document is self-contained.

## What this project is
- **XtermSharp.Net**: a C# VT/xterm-style terminal engine (headless). It owns buffer/reflow/parser state.
- **XtermSharp.Net.Avalonia**: an Avalonia control that renders the engine buffer via Skia (`TerminalControl.cs` custom draw operation) and bridges host I/O via `TerminalBridge`.
- Repo: `XtermSharp.Net/` (.NET 8/10). Tests: xUnit.

## What was already fixed (engine side)
Narrow reflow and deferred-wrap bugs in the engine were fixed:
- `ReflowNarrower` now remaps cursor, uses correct insertion/rearrange, clears full tail after reflow.
- `Buffer.Resize` reflows before clamping X and trims lines after shrink.
- Deferred wrap (`X == cols` pending-wrap position) is preserved in `InputHandler.Print` and normalized by cursor/erase operations.

Engine tests pass (90 pass, 0 fail): reflow repros, auto-wrap, erase/editing, xterm conformance fixtures.

## Remaining symptom (reported by visual captures)
After terminal width decrease / narrow reflow, the UI sometimes showed stale visual artifacts:
- stray glyphs left behind (examples reported: `°`, disconnected ring/box fragments, stale tail chars),
- fragments of previously wrapped content remaining after the line should have been rewrapped/cleared.

A second related symptom: an earlier "band-aid" attempt to clear trailing cells in the renderer/control caused loss of 256-color rendering in some cases. Any fix must preserve 256-color / true-color correctness.

## How rendering currently works
`TerminalControl` (Avalonia) uses a custom `ICustomDrawOperation` (`TerminalDrawOperation.Render`):
- On each render it takes `_bridge.AcquireLock()`, resolves colors, then does `canvas.Clear(colors.Background);` (full clear).
- It iterates visible rows `0..pixelRows-1` mapped to buffer lines by `buffer.ViewportY + row`.
- It skips rows where `Buffer.GetLine(lineIndex) == null` (`break`).
- It builds horizontal runs of cells with the same fg/bg/attribute and draws them with `canvas.DrawRect` (background) and `canvas.DrawText` / glyph path (`DrawGlyphRun`).
- For space/blank glyphs it may skip text drawing but still draws background when bg differs from default.
- A frame timer (`DispatcherTimer`, ~16ms) invalidates visual when dirty or blink phase changes.

`ArrangeOverride` computes cols/rows from arranged size and calls `_bridge.NotifyViewportResized(cols, rows, pixelW, pixelH)` when size changes.

## Why this is puzzling
Because the renderer clears the whole canvas every frame and redraws from buffer state, stale pixels should not survive if the engine buffer is correct and the control is drawing the correct cells/regions. That suggests one of:
1. Engine buffer still contains stale non-space cells in some resize/reflow path (engine bug not covered by current tests).
2. Renderer skips drawing/clearing some cells (e.g. treats them as "blank/default" incorrectly, or uses wrong line length / wrong Code==0 handling / uses stale row mapping).
3. Resize notification ordering causes a frame to render old geometry against new layout (cols/rows/cell metrics mismatch) leaving uncovered regions.
4. The stale artifact came from a previous control/renderer workaround (e.g. clearing only trailing cells) that was incomplete or interacted badly with 256-color attribute resolution.
5. The visual artifact is actually in scrollback/viewport mapping (`ViewportY`) rather than in line cells.

## What is needed from research
1. Given this architecture (full-canvas clear + redraw from buffer), what are the most plausible causes of stale glyph remnants after resize/reflow in a terminal renderer?
2. How should an Avalonia/Skia terminal control handle resize + reflow to guarantee no stale remnants: when to resize engine, when to invalidate, whether to clear/draw full bounds, and how to avoid partial-row/partial-width leftovers when cols shrink?
3. How to preserve 256-color/truecolor while fixing remnants? (What mistakes cause "clearing tail cells" or repaint logic to lose indexed colors?)
4. Suggest a minimal, testable fix strategy in this codebase style (C#/Avalonia/Skia), and a way to prove it with an automated test (headless Avalonia render test / bitmap pixel assertion / or engine-buffer invariant test) rather than manual screenshot only.
5. Provide a concrete checklist of edge cases: narrow resize, wide resize, reflowed wrapped line, cursor line, scrollback viewport, default-bg vs colored-bg cells, 256-color cells.

## Constraints
- Must not regress 256-color / true-color rendering.
- Keep fix small and consistent with vendored code style.
- Prefer deterministic automated proof (test) over screenshot-only.
- Engine tests currently pass; don't break them.
