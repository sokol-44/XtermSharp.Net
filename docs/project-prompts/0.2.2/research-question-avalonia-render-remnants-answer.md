Even when `TerminalDrawOperation.Render` calls `canvas.Clear(colors.Background)` on every frame, stale glyph remnants survive after a narrow resize when **the Skia clip/draw bounds are smaller than the control's visual surface**, **layout and buffer dimensions tear across frames**, or **cleared `CharData.Null` / spacer cells are misclassified as printable glyphs**.

## 1. Root Causes of Stale Remnants After Resize/Reflow

* **Clipped `canvas.Clear()` via undersized `ICustomDrawOperation.Bounds**`: In Avalonia's Skia backend (`ISkiaSharpApiLeaseFeature`), `ImmediateDrawingContext` clips `SKCanvas` to `ICustomDrawOperation.Bounds` (and the control's invalidated region) before invoking `Render`. `SKCanvas.Clear()` only clears pixels inside the active clip rectangle. If `TerminalDrawOperation.Bounds` is constructed from snapped grid dimensions (`cols * _cellWidth`, `rows * _cellHeight`) rather than the control's full arranged `Bounds`, the right and bottom fractional pixel gutters (`Bounds.Width - cols * _cellWidth`) are never cleared when `cols` shrinks, leaving old glyph fragments stranded at the edges.


* **Stale draw-operation reuse (`ICustomDrawOperation.Equals`) or missing dirty invalidation**: If `TerminalDrawOperation.Equals` does not compare buffer generation, `Bounds`, and cell metrics, Avalonia's compositor can skip re-executing `Render` across a resize. Similarly, if `TerminalBridge.NotifyViewportResized` resizes `Terminal` without marking the bridge's dirty flag (or without an immediate `InvalidateVisual()`), the 60 FPS `DispatcherTimer` skips the frame.


* **Rendering `CharData.Null` (`Rune == '\u0200'`) or `Width == 0` spacer cells**: In `XtermSharp.Net`, `CharData.Null` stores `Code == 0` and `Rune == '\u0200'` (`Ȁ`), while wide characters occupy two cells (`Width == 2` followed by a trailing `Width == 0` spacer). When `ReflowNarrower` clears reflow tails or pads a split wide character at `newCols - 1` with `CharData.Null`, any renderer run builder that checks `cell.Rune != '\0'` instead of `cell.Code == 0 || cell.Width == 0` draws `'\u0200'` or stale spacer runes as stray ring/degree/box glyphs (`°`, `Ȁ`, or tofu boxes).


* **Over-reading `BufferLine.Length` when reflow is disabled or lines are unshrunk**: On the alternate screen buffer (`IsReflowEnabled == false`), or whenever a `BufferLine` backing array retains `oldCols` length after a shrink, iterating `0 .. line.Length - 1` instead of `0 .. Math.Min(buffer.Cols, line.Length) - 1` draws stale cells past the new right margin.


* **Single-pass interleaved background/glyph drawing**: Drawing cell backgrounds and text interleaved per horizontal run allows a subsequent run's `DrawRect` to clip the left overhang of an italic/box-drawing glyph while leaving the right overhang at the end of a line unclipped whenever the trailing run uses default background (which skips `DrawRect`).

---

## 2. Resize + Reflow Rendering Contract in Avalonia / Skia

To eliminate torn frames and partial-row/partial-width leftovers, enforce a deterministic three-stage pipeline across `TerminalControl`, `TerminalBridge`, and `TerminalDrawOperation`:

1. **Compute grid size in `ArrangeOverride` and resize atomically**: Ignore degenerate `0x0` or sub-cell layout passes (`finalSize.Width < _cellWidth || finalSize.Height < _cellHeight`) so collapsing splitters or hidden tabs never resize the buffer to `2x1`. When `cols` or `rows` changes, call `_bridge.NotifyViewportResized(...)`—which acquires `_bridge.AcquireLock()`, calls `_terminal.Resize(cols, rows)`, and increments a monotonic `RenderGeneration` counter—and immediately call `InvalidateVisual()` on the control.


2. **Clear full control `Bounds`, not snapped grid `Bounds**`: Pass `new Rect(0, 0, Bounds.Width, Bounds.Height)` to `TerminalDrawOperation.Bounds` and clip `SKCanvas` to `Bounds` before calling `canvas.Clear(colors.Background)`. That guarantees every pixel inside the control—including the right and bottom fractional gutters—is wiped on every frame.
3. **Read dimensions inside the lock and render in two passes**: Inside `TerminalDrawOperation.Render`, acquire `_bridge.AcquireLock()` and read `buffer.Cols`, `buffer.Rows`, and `buffer.ViewportY` directly from the locked buffer (never from fields cached on `TerminalControl` during `Measure`/`Arrange`). Execute **Pass 1 (all non-default cell backgrounds)** across all visible rows before **Pass 2 (all foreground glyphs and decorations)** so glyph overhangs are never clipped by neighbor background rects.

---

## 3. Preserving 256-Color and TrueColor When Fixing Tail Remnants

In `XtermSharp`, `CharData.Attribute` packs the 9-bit background color (`0..255` = indexed palette, `256` = default background), 9-bit foreground color (`0..255` = indexed palette, `257` = default foreground), SGR style flags, and 24-bit RGB flags into a single integer (`CharData.DefaultAttr != 0`). Earlier tail-clearing workarounds typically lose 256-color rendering for three reasons:

* **Treating `Code == 0` / blank cells as "skip background"**: Under Background Color Erase (`BCE`), sequences like `\x1b[48;5;236m\x1b[K` fill trailing cells with `Code == 0` (or `' '`) and `Attribute` carrying 256-color background `236`. Skipping background `DrawRect` whenever a cell is blank/null erases valid 256-color status bars and prompt fills.
* **Synthesizing cleared cells with `Attribute = 0` or mutating `BufferLine` during render**: Constructing replacement cells with `Attribute = 0` sets `fg = 0, bg = 0` (ANSI Black) instead of `CharData.DefaultAttr`, and mutating `BufferLine` from the UI thread races with `InputHandler` SGR state. `TerminalDrawOperation` must treat `BufferLine` as strictly read-only.
* **Masking color fields to 4-bit (`& 0x0F`) or conflating `256`/`257` with index `0**`: Background resolution must check `bg != DefaultBg` across all modes (16-color, 256-color `0..255`, 24-bit RGB, and SGR inverse) independently of whether `IsBlankGlyph(cell)` skips foreground text drawing.

---

## 4. Minimal Fix Strategy & Automated Pixel Verification

### A. `TerminalBridge.cs` (Atomic Resize + Generation Tracking)

```csharp
public sealed class TerminalBridge
{
    private readonly object _syncLock = new();
    private readonly Terminal _terminal;
    private long _renderGeneration;
    private volatile bool _isDirty = true;

    public object AcquireLock() => _syncLock;
    public long RenderGeneration => Volatile.Read(ref _renderGeneration);

    public void MarkDirty()
    {
        Interlocked.Increment(ref _renderGeneration);
        _isDirty = true;
    }

    public bool ConsumeDirty()
    {
        if (!_isDirty) return false;
        _isDirty = false;
        return true;
    }

    public bool NotifyViewportResized(int cols, int rows, int pixelWidth, int pixelHeight)
    {
        cols = Math.Max(2, cols);
        rows = Math.Max(1, rows);

        lock (_syncLock)
        {
            if (_terminal.Cols == cols && _terminal.Rows == rows)
                return false;

            _terminal.Resize(cols, rows);
            MarkDirty();
        }

        ViewportResized?.Invoke(this, new ViewportSize(cols, rows, pixelWidth, pixelHeight));
        return true;
    }
}

```

### B. `TerminalDrawOperation.cs` (Full-Bounds Clear + Two-Pass + 256-Color Safe)

```csharp
internal sealed class TerminalDrawOperation : ICustomDrawOperation
{
    private readonly TerminalBridge _bridge;
    private readonly Terminal _terminal;
    private readonly double _cellWidth;
    private readonly double _cellHeight;
    private readonly long _generation;

    public Rect Bounds { get; }

    public TerminalDrawOperation(
        Rect bounds,
        TerminalBridge bridge,
        Terminal terminal,
        double cellWidth,
        double cellHeight,
        long generation)
    {
        Bounds = bounds; // Must be new Rect(0, 0, control.Bounds.Width, control.Bounds.Height)
        _bridge = bridge;
        _terminal = terminal;
        _cellWidth = cellWidth;
        _cellHeight = cellHeight;
        _generation = generation;
    }

    public void Dispose() { }
    public bool HitTest(Point p) => Bounds.Contains(p);

    public bool Equals(ICustomDrawOperation? other) =>
        other is TerminalDrawOperation op &&
        ReferenceEquals(_bridge, op._bridge) &&
        Bounds == op.Bounds &&
        _cellWidth.Equals(op._cellWidth) &&
        _cellHeight.Equals(op._cellHeight) &&
        _generation == op._generation;

    public void Render(ImmediateDrawingContext context)
    {
        var leaseFeature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>();
        if (leaseFeature is null)
            return;

        using var lease = leaseFeature.Lease();
        var canvas = lease.SkCanvas;

        lock (_bridge.AcquireLock())
        {
            var colors = ResolveThemeColors();
            canvas.Save();
            canvas.ClipRect(new SKRect(0, 0, (float)Bounds.Width, (float)Bounds.Height));

            // Full-bounds clear wipes shrunk right/bottom fractional gutters and unused rows
            canvas.Clear(colors.Background);

            var buffer = _terminal.Buffer;
            int cols = buffer.Cols;
            int rows = buffer.Rows;
            int viewportY = buffer.ViewportY;

            if (cols <= 0 || rows <= 0 || _cellWidth <= 0 || _cellHeight <= 0)
            {
                canvas.Restore();
                return;
            }

            // Pass 1: Backgrounds for ALL cells (including Code==0 / space cells with 256-color or RGB bg)
            for (int row = 0; row < rows; row++)
            {
                var line = buffer.GetLine(viewportY + row);
                if (line is null)
                    continue;

                int maxCol = Math.Min(cols, line.Length);
                int col = 0;
                while (col < maxCol)
                {
                    var cell = line[col];
                    int step = Math.Max(1, cell.Width);
                    var bg = ResolveBackgroundColor(cell, colors);
                    if (bg == colors.Background)
                    {
                        col += step;
                        continue;
                    }

                    int runStart = col;
                    col += step;
                    while (col < maxCol)
                    {
                        var next = line[col];
                        if (ResolveBackgroundColor(next, colors) != bg)
                            break;
                        col += Math.Max(1, next.Width);
                    }

                    var rect = SnapCellRect(runStart, row, col - runStart, 1, _cellWidth, _cellHeight);
                    using var bgPaint = new SKPaint { Color = bg, Style = SKPaintStyle.Fill };
                    canvas.DrawRect(rect, bgPaint);
                }
            }

            // Pass 2: Foreground glyphs & text decorations (skips CharData.Null and Width==0 wide spacers)
            for (int row = 0; row < rows; row++)
            {
                var line = buffer.GetLine(viewportY + row);
                if (line is null)
                    continue;

                int maxCol = Math.Min(cols, line.Length);
                int col = 0;
                while (col < maxCol)
                {
                    var cell = line[col];
                    if (cell.Width == 0 || IsBlankGlyph(cell))
                    {
                        col++;
                        continue;
                    }

                    int step = Math.Max(1, cell.Width);
                    // Coalesce matching (fg, style) cells into a run and draw text/underline/strikethrough
                    DrawForegroundRun(canvas, line, row, col, maxCol, colors);
                    col += step;
                }
            }

            DrawCursorAndSelection(canvas, buffer, colors);
            canvas.Restore();
        }
    }

    private static bool IsBlankGlyph(in CharData cell) =>
        cell.Code == 0 || cell.Rune == '\0' || cell.Rune == ' ' || cell.Rune == '\u0200';

    private static SKRect SnapCellRect(int col, int row, int colSpan, int rowSpan, double cellW, double cellH) =>
        new(
            (float)Math.Floor(col * cellW),
            (float)Math.Floor(row * cellH),
            (float)Math.Ceiling((col + colSpan) * cellW),
            (float)Math.Ceiling((row + rowSpan) * cellH));
}

```

### C. Automated Headless Skia Pixel Test (`XtermSharp.Net.Avalonia.Tests`)

Configure `AvaloniaTestApplication` with `.UseSkia()` and `UseHeadlessDrawing = false` so `Window.CaptureRenderedFrame()` executes `TerminalDrawOperation.Render` onto a real Skia `WriteableBitmap`:

```csharp
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using XtermSharp.Net;
using XtermSharp.Net.Avalonia;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

public sealed class TerminalResizeRenderPixelTests
{
    [AvaloniaFact]
    public void NarrowResize_ClearsStaleTailPixels_AndPreserves256Color()
    {
        var terminal = new Terminal(new TerminalOptions { Cols = 40, Rows = 10 });
        var bridge = new TerminalBridge(terminal);
        var control = new TerminalControl(bridge)
        {
            FontFamily = new FontFamily("Consolas, Monospace"),
            FontSize = 14
        };

        var window = new Window { Width = 400, Height = 200, Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        // Write 256-color background (index 196 = #ff0000) + text extending into cols 20..38
        terminal.Feed("\x1b[48;5;196;38;5;231mHELLO_256_COLOR_WORLD_AND_TAIL_GLYPHS\x1b[0m");
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();

        // Shrink width to 200px to trigger narrow reflow and leave a shrunk right region
        window.Width = 200;
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();

        using WriteableBitmap? frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);

        // 1. Row 0 left cell retains 256-color #ff0000 background after reflow
        Color activeCellBg = ReadPixel(frame, x: 10, y: 8);
        Assert.True(activeCellBg.R > 200 && activeCellBg.G < 40 && activeCellBg.B < 40);

        // 2. Right-hand cleared margin / gutter contains only pure default background (no stray ink)
        Color defaultBg = ReadPixel(frame, x: 195, y: 190);
        for (int x = 165; x < 198; x++)
        {
            for (int y = 2; y < 16; y++)
            {
                Assert.Equal(defaultBg, ReadPixel(frame, x, y));
            }
        }
    }

    private static Color ReadPixel(WriteableBitmap bitmap, int x, int y)
    {
        using ILockedFramebuffer fb = bitmap.Lock();
        unsafe
        {
            byte* p = (byte*)fb.Address + y * fb.RowBytes + x * 4;
            return fb.Format == PixelFormat.Bgra8888
                ? Color.FromArgb(p[3], p[2], p[1], p[0])
                : Color.FromArgb(p[3], p[0], p[1], p[2]);
        }
    }
}

```

---

## 5. Edge-Case Verification Checklist

* **Narrow resize (`oldCols > newCols`)**: Verify `TerminalDrawOperation.Bounds` covers the full `control.Bounds` (not `cols * _cellWidth`), that `Math.Min(buffer.Cols, line.Length)` bounds cell iteration on both normal and alternate (`\x1b[?1049h`) screens, and that `Code == 0` / `Rune == '\u0200'` tail cells produce zero ink.


* **Wide resize (`oldCols < newCols`)**: Verify continuation lines (`IsWrapped == true`) rejoin onto the head line and the vacated rows below clear completely without bottom-row remnants.


* **Reflowed wrapped lines & CJK wide glyphs**: Verify a width-2 glyph pushed from `newCols - 1` onto the next line leaves a non-rendering `CharData.Null` cell at `newCols - 1`, and that its `Width == 0` trailing spacer cell on the continuation line is skipped in Pass 2.


* **Cursor line**: Verify reflowing the line containing `Buffer.YBase + Buffer.Y` updates both the text and cursor overlay to the remapped `(Buffer.X, Buffer.Y)` and clamps `Buffer.X` inside `[0, cols - 1]` when deferred wrap (`X == cols`) was active before resize.


* **Scrollback viewport (`ViewportY`)**: Verify shrinking width while scrolled up (`ViewportY < YBase`) keeps `0 <= ViewportY <= YBase` and renders all `rows` cleanly without breaking early on sparse lines.
* **Default-bg vs. colored-bg cells (BCE)**: Verify `\x1b[48;5;236m\x1b[K` renders the 256-color background across all trailing `Code == 0` cells in Pass 1 while skipping glyph drawing in Pass 2.
* **256-color & truecolor cells**: Verify palette indices `0..255`, 24-bit RGB, and SGR inverse (`\x1b[7m`) with `DefaultColor` (`256`/`257`) resolve identically before and after resize.

---

## 6. Recommended Tools & Packages

* **`Avalonia.Headless.XUnit` (`12.1.6`) + `Avalonia.Skia` (`12.1.6`) + `xunit.v3` (`3.2.2`)**: Runs full Skia rasterization (`UseHeadlessDrawing = false`) and `CaptureRenderedFrame()` pixel assertions in CI without a display server (keep `xunit.v3` pinned to `3.2.2` to avoid `AvaloniaFactDiscoverer` discovery breaks on 4.x).


* **`SKBitmap.Encode(SKEncodedImageFormat.Png, 100)` (via `Avalonia.Skia`)**: Saves captured `WriteableBitmap` frames as PNG artifacts on assertion failure so CI logs include exact visual diffs.
* **`Verify.XunitV3` + `Verify.ImageSharp**`: Optional snapshot testing for golden-image pixel regression checks across resize/reflow sequences.
* **Avalonia DevTools (`F12` / `this.AttachDevTools()`) & Skia `SKPictureRecorder**`: Inspects `TerminalControl.Bounds`, clip rects, and `RenderScaling` live during window drags, or records `.skp` draw-command streams to verify `clear`/`drawRect`/`drawText` bounds frame-by-frame.
