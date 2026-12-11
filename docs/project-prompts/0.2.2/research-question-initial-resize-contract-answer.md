## 1. Terminal + PTY Lifecycle Contract (xterm.js / SSH Model)

In an xterm.js-style terminal paired with a real PTY (such as SSH.NET's `ShellStream` over RFC 4254), terminal dimensions are maintained by **two independent state machines** that must converge before or immediately as the remote shell initializes:

1. **Local Viewport & Buffer State (`TerminalControl` + `TerminalBridge` + `Terminal`):**
* The headless `Terminal` engine initializes to fallback dimensions (`80x24`), while `TerminalControl` only knows its real grid dimensions (`cols`, `rows`) after Avalonia resolves font metrics (`_cellWidth`, `_cellHeight`) and executes a non-empty layout pass (`ArrangeOverride`).


2. **Remote Kernel PTY (`TIOCGWINSZ` via SSH `pty-req` and `window-change`):**
* Over SSH (RFC 4254 §6.2 & §6.7), the remote PTY receives its initial dimensions **inside the `pty-req` channel request** (`SshClient.CreateShellStream(term, cols, rows, pixelW, pixelH, ...)`).
* If the host creates the `ShellStream` with hardcoded `80x24`—or before `TerminalControl` finishes its first valid `ArrangeOverride`—the remote shell (`bash`, `zsh`, `mc`, `htop`) reads `80x24` from `TIOCGWINSZ` and formats its startup output at 80 columns.
* Any subsequent size change must be pushed via an RFC 4254 `window-change` request (`ShellStream.ChangeWindowSize(cols, rows, pixelW, pixelH)`), which delivers `SIGWINCH` to the foreground process group.



### Required Synchronization Invariant

The sizing contract must be **both pull-based and level-triggered push-based**, never purely edge-triggered:

* **Pull on PTY creation:** When creating the PTY (`CreateShellStream`), the host must read the control's current computed viewport size (`Cols`, `Rows`, `PixelWidth`, `PixelHeight`) if already measured (or wait one layout tick for the initial measure if the control is already attached).
* **Level-triggered push on bind and change:** `TerminalBridge` must retain its latest valid viewport state alongside a monotonic `SizeGeneration` counter. Whenever a PTY attaches—or whenever `SizeGeneration` advances—the host compares `bridge.SizeGeneration` against `_lastSentGeneration` for that PTY channel and sends `ChangeWindowSize` if they differ.

---

## 2. Avalonia Control Lifecycle: Where Initial Size Must Be Computed

| Lifecycle Stage | `Bounds` / Font State | Role in Terminal Sizing |
| --- | --- | --- |
| **Constructor** | `Bounds == 0x0`; `VisualRoot` and `RenderScaling` are `null`. | **Do not compute or report size.** Font fallback and DPI scaling are not yet resolved. |
| **`OnAttachedToVisualTree`** | `TopLevel` / `RenderScaling` available; `Bounds` is still `0x0` until layout runs. | Refresh font metrics, reset stale previous-attachment tracking (`_lastReportedCols = 0`), call `InvalidateMeasure()` + `InvalidateArrange()`, and start the render timer.

 |
| **`MeasureOverride`** | Receives `availableSize` (which can be `Infinity` inside scroll/stack containers). | Compute `_cellWidth` / `_cellHeight` from font metrics. **Return `new Size(0, 0)**` (or minimal `2 * _cellWidth` x `1 * _cellHeight`), **not** `Terminal.Cols * _cellWidth`. Returning `80 * _cellWidth` inflates `DesiredSize` and biases parent splitters/tabs toward 80x24. |
| **`ArrangeOverride`** | Receives authoritative `finalSize` from parent layout. | **Primary size computation site.** Ignore degenerate pre-layout/hidden passes (`finalSize.Width < _cellWidth` or `finalSize.Height < _cellHeight`). Otherwise compute `cols`, `rows`, `pixelW`, `pixelH` and call `_bridge.NotifyViewportResized(...)`. |
| **`OnPropertyChanged` / DPI Change** | `Bounds` already valid; font or `RenderScaling` changed. | Recompute `_cellWidth` / `_cellHeight`; if `Bounds` is valid, immediately recompute `(cols, rows)` and notify `_bridge` without waiting for a window resize. |
| **`OnDetachedFromVisualTree`** | Control removed from visual tree (e.g., tab switch or pane undock). | Stop render timer and mark viewport unattached (`_lastReportedCols = 0`, `_lastReportedRows = 0`) so reattachment always re-verifies and re-reports size.

 |

### Critical Trap to Avoid in `ArrangeOverride`

In Avalonia, a control inside a `TabControl`, `DockPanel`, or collapsing split pane frequently receives an initial `ArrangeOverride(new Size(0, 0))` pass before the window finishes opening.

* Clamping `0 / _cellWidth` to `Math.Max(2, 0)` and reporting `2x1` to `TerminalBridge` will resize the terminal buffer to **2 columns** and potentially send `pty-req(2, 1)` over SSH.
* **Rule:** If `finalSize.Width < _cellWidth || finalSize.Height < _cellHeight`, return `finalSize` immediately **without** updating `Terminal` or `TerminalBridge`.

---

## 3. Handling Startup, Race Conditions, Reattach, and Font Changes

1. **Control is attached *before* the SSH session is ready:**
* `ArrangeOverride` runs during initial window layout and records `CurrentViewport = (cols, rows, pixelW, pixelH)` with `HasViewport = true` and `SizeGeneration = 1` on `TerminalBridge`.
* Even though no SSH listener was subscribed when `ArrangeOverride` ran, the state persists on `TerminalBridge`. When `CsSshClient` connects 300 ms later, it reads `bridge.Cols` / `bridge.Rows` directly for `CreateShellStream` and sets `_lastSentGeneration = bridge.SizeGeneration`.


2. **SSH session becomes ready *before* final `ArrangeOverride`:**
* If the host creates `ShellStream` before `bridge.HasViewport` is `true` (e.g., background auto-connect before the view is shown), `CreateShellStream` uses the fallback `80x24` and records `_lastSentGeneration = 0`.
* As soon as `TerminalControl` receives its real `ArrangeOverride`, `TerminalBridge` updates `CurrentViewport`, increments `SizeGeneration` to `1`, and raises `ViewportResized`. The host sees `1 != _lastSentGeneration` and immediately invokes `ShellStream.ChangeWindowSize(...)`.


3. **Session or control is reattached (tab switch, dock move, reconnect):**
* **Control reattached to visual tree:** `OnDetachedFromVisualTree` clears `_lastReportedCols` / `_lastReportedRows`. When `OnAttachedToVisualTree` triggers `ArrangeOverride`, `TerminalBridge` re-evaluates dimensions and, if the host tracks per-session `_lastSentGeneration` (or calls `bridge.InvalidateViewport()` on attach), resends `ChangeWindowSize`.
* **New SSH session bound to an existing `TerminalControl`:** The new `PtyResizeSynchronizer` instance starts with `_lastSentGeneration = 0`. Because `bridge.SizeGeneration` is already `>= 1`, binding the new `ShellStream` immediately triggers a single `ChangeWindowSize` sync even though the window never resized.


4. **Font metrics or DPI scaling changes (`FontSize`, `FontFamily`, monitor DPI move):**
* `OnPropertyChanged` (for `FontFamily`, `FontSize`, `FontWeight`, `FontStyle`) and `TopLevel.ScalingChanged` recompute `_cellWidth` and `_cellHeight`.
* If `Bounds.Width >= _cellWidth && Bounds.Height >= _cellHeight`, the control immediately recalculates `cols = floor(Bounds.Width / _cellWidth)` and `rows = floor(Bounds.Height / _cellHeight)` and calls `_bridge.NotifyViewportResized(...)`. Because `(cols, rows)` changed, `SizeGeneration` increments and the PTY receives `ChangeWindowSize`.



---

## 4. Proposed API & Behavior Contract

### A. `XtermSharp.Net.Avalonia` (`ViewportSize`, `TerminalBridge`, `TerminalControl`)

```csharp
namespace XtermSharp.Net.Avalonia;

public readonly record struct ViewportSize(int Cols, int Rows, int PixelWidth, int PixelHeight)
{
    public bool IsValid => Cols >= 2 && Rows >= 1;
}

public sealed class TerminalBridge
{
    private readonly Terminal _terminal;
    private ViewportSize _currentViewport;
    private long _sizeGeneration;

    public TerminalBridge(Terminal terminal)
    {
        _terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
    }

    /// <summary>True once TerminalControl has completed at least one non-empty layout pass.</summary>
    public bool HasViewport => _currentViewport.IsValid;

    /// <summary>Latest measured viewport dimensions, or fallback Terminal dimensions before first layout.</summary>
    public ViewportSize CurrentViewport => _currentViewport.IsValid
        ? _currentViewport
        : new ViewportSize(_terminal.Cols, _terminal.Rows, 0, 0);

    /// <summary>Monotonically increments whenever (Cols, Rows, PixelWidth, PixelHeight) changes.</summary>
    public long SizeGeneration => Volatile.Read(ref _sizeGeneration);

    /// <summary>Raised on the UI thread whenever viewport dimensions change.</summary>
    public event EventHandler<ViewportSize>? ViewportResized;

    /// <summary>
    /// Called by TerminalControl during ArrangeOverride or font/DPI metric updates.
    /// Applies Terminal.Resize and raises ViewportResized only when dimensions actually change.
    /// </summary>
    public bool NotifyViewportResized(int cols, int rows, int pixelWidth, int pixelHeight)
    {
        cols = Math.Max(2, cols);
        rows = Math.Max(1, rows);
        pixelWidth = Math.Max(0, pixelWidth);
        pixelHeight = Math.Max(0, pixelHeight);

        var next = new ViewportSize(cols, rows, pixelWidth, pixelHeight);
        if (_currentViewport == next)
            return false;

        _currentViewport = next;
        Interlocked.Increment(ref _sizeGeneration);

        if (_terminal.Cols != cols || _terminal.Rows != rows)
            _terminal.Resize(cols, rows);

        ViewportResized?.Invoke(this, next);
        return true;
    }

    /// <summary>
    /// Forces SizeGeneration to increment and re-raises ViewportResized if a valid viewport exists.
    /// Call when reattaching a session or rebinding a PTY stream.
    /// </summary>
    public void RequestViewportSync()
    {
        if (!_currentViewport.IsValid)
            return;

        Interlocked.Increment(ref _sizeGeneration);
        ViewportResized?.Invoke(this, _currentViewport);
    }
}

```

In `TerminalControl`:

```csharp
protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
{
    base.OnAttachedToVisualTree(e);
    _lastReportedCols = 0;
    _lastReportedRows = 0;
    UpdateCellMetrics();
    InvalidateMeasure();
    InvalidateArrange();
    StartFrameTimer();
}

protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
{
    StopFrameTimer();
    _lastReportedCols = 0;
    _lastReportedRows = 0;
    base.OnDetachedFromVisualTree(e);
}

protected override Size MeasureOverride(Size availableSize)
{
    UpdateCellMetrics();
    // Do not return Terminal.Cols * _cellWidth; let the parent container dictate viewport size.
    return default;
}

protected override Size ArrangeOverride(Size finalSize)
{
    UpdateCellMetrics();

    if (_cellWidth > 0 && _cellHeight > 0 &&
        finalSize.Width >= _cellWidth && finalSize.Height >= _cellHeight)
    {
        int cols = Math.Max(2, (int)Math.Floor(finalSize.Width / _cellWidth));
        int rows = Math.Max(1, (int)Math.Floor(finalSize.Height / _cellHeight));
        double scale = VisualRoot?.RenderScaling ?? 1.0;
        int pixelW = (int)Math.Round(finalSize.Width * scale);
        int pixelH = (int)Math.Round(finalSize.Height * scale);

        if (cols != _lastReportedCols || rows != _lastReportedRows)
        {
            _lastReportedCols = cols;
            _lastReportedRows = rows;
            _bridge.NotifyViewportResized(cols, rows, pixelW, pixelH);
        }
    }

    return finalSize;
}

protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
{
    base.OnPropertyChanged(change);

    if (change.Property == FontFamilyProperty ||
        change.Property == FontSizeProperty ||
        change.Property == FontWeightProperty ||
        change.Property == FontStyleProperty)
    {
        UpdateCellMetrics();
        InvalidateArrange();
    }
}

```

### B. Required Host Contract (`CsSshClient`)

`CsSshClient` must wrap each `ShellStream` lifecycle with a small generation-tracked synchronizer so that (1) `CreateShellStream` uses the measured size whenever available, and (2) any post-connect layout completion or resize pushes `ChangeWindowSize` exactly once per `SizeGeneration`:

```csharp
public sealed class SshPtyResizeSync : IDisposable
{
    private readonly TerminalBridge _bridge;
    private readonly ShellStream _shellStream;
    private long _lastSentGeneration;

    public SshPtyResizeSync(TerminalBridge bridge, ShellStream shellStream)
    {
        _bridge = bridge;
        _shellStream = shellStream;
        _bridge.ViewportResized += OnViewportResized;

        // Immediately sync if TerminalControl already arranged before or during SSH connect
        SyncIfNeeded();
    }

    public static ShellStream CreateSyncedShellStream(
        SshClient client,
        TerminalBridge bridge,
        string terminalName = "xterm-256color",
        int bufferSize = 4096)
    {
        // Pull latest measured viewport if layout already ran; otherwise falls back to Terminal.Cols/Rows
        var initial = bridge.CurrentViewport;
        return client.CreateShellStream(
            terminalName,
            (uint)initial.Cols,
            (uint)initial.Rows,
            (uint)initial.PixelWidth,
            (uint)initial.PixelHeight,
            bufferSize);
    }

    private void OnViewportResized(object? sender, ViewportSize size) => SyncIfNeeded();

    private void SyncIfNeeded()
    {
        if (!_bridge.HasViewport)
            return;

        long gen = _bridge.SizeGeneration;
        if (Interlocked.Exchange(ref _lastSentGeneration, gen) == gen)
            return;

        var vp = _bridge.CurrentViewport;
        _shellStream.ChangeWindowSize(
            (uint)vp.Cols,
            (uint)vp.Rows,
            (uint)vp.PixelWidth,
            (uint)vp.PixelHeight);
    }

    public void Dispose() => _bridge.ViewportResized -= OnViewportResized;
}

```

---

## 5. Automated Avalonia Headless Tests (`XtermSharp.Net.Avalonia.Tests`)

In `tests/XtermSharp.Net.Avalonia.Tests/`, use `Avalonia.Headless.XUnit` (`12.1.6`) with `xunit.v3` pinned to `3.2.2` (newer `xunit.v3` `4.x` breaks `AvaloniaFactDiscoverer` discovery). Using `[AvaloniaFact]` and `Dispatcher.UIThread.RunJobs()` deterministically exercises `MeasureOverride` and `ArrangeOverride` without real SSH or timers:

```csharp
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using XtermSharp.Net;
using XtermSharp.Net.Avalonia;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

public sealed class TerminalViewportResizeTests
{
    [AvaloniaFact]
    public void InitialAttach_ReportsNonDefaultSizeOnce_AndIgnoresRedundantLayoutPasses()
    {
        var terminal = new Terminal(new TerminalOptions { Cols = 80, Rows = 24 });
        var bridge = new TerminalBridge(terminal);
        var reported = new List<ViewportSize>();
        bridge.ViewportResized += (_, size) => reported.Add(size);

        var control = new TerminalControl(bridge)
        {
            FontFamily = new FontFamily("Consolas, Monospace"),
            FontSize = 14
        };

        // Narrow pane (not 80x24)
        var window = new Window { Width = 320, Height = 240, Content = control };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.True(bridge.HasViewport);
        Assert.Single(reported);
        Assert.NotEqual(80, reported[0].Cols);
        Assert.Equal(reported[0].Cols, terminal.Cols);
        Assert.Equal(reported[0].Rows, terminal.Rows);
        Assert.Equal(1, bridge.SizeGeneration);

        // Triggering redundant measure/arrange with identical bounds must not spam resize
        control.InvalidateMeasure();
        control.InvalidateArrange();
        Dispatcher.UIThread.RunJobs();

        Assert.Single(reported);
        Assert.Equal(1, bridge.SizeGeneration);
    }

    [AvaloniaFact]
    public void CollapsedZeroBoundsArrange_DoesNotEmitFake2x1Size()
    {
        var terminal = new Terminal(new TerminalOptions { Cols = 80, Rows = 24 });
        var bridge = new TerminalBridge(terminal);
        var reported = new List<ViewportSize>();
        bridge.ViewportResized += (_, size) => reported.Add(size);

        var control = new TerminalControl(bridge);
        var host = new Border { Width = 0, Height = 0, Child = control };
        var window = new Window { Width = 400, Height = 300, Content = host };
        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.False(bridge.HasViewport);
        Assert.Empty(reported);
        Assert.Equal(80, terminal.Cols);
        Assert.Equal(24, terminal.Rows);

        // Once pane expands to real size, initial viewport is reported
        host.Width = 400;
        host.Height = 300;
        Dispatcher.UIThread.RunJobs();

        Assert.True(bridge.HasViewport);
        Assert.Single(reported);
        Assert.True(reported[0].Cols > 2);
    }

    [AvaloniaFact]
    public void DetachAndReattach_AndFontSizeChange_TriggerFreshSync()
    {
        var terminal = new Terminal(new TerminalOptions { Cols = 80, Rows = 24 });
        var bridge = new TerminalBridge(terminal);
        var reported = new List<ViewportSize>();
        bridge.ViewportResized += (_, size) => reported.Add(size);

        var control = new TerminalControl(bridge) { FontSize = 14 };
        var panel = new Grid();
        panel.Children.Add(control);

        var window = new Window { Width = 480, Height = 320, Content = panel };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Assert.Single(reported);

        // 1. Simulate tab switch / pane detach & reattach with new session sync request
        panel.Children.Remove(control);
        Dispatcher.UIThread.RunJobs();

        panel.Children.Add(control);
        bridge.RequestViewportSync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(2, reported.Count);

        // 2. Simulate font size change without window resize
        control.FontSize = 20;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(3, reported.Count);
        Assert.True(reported[2].Cols < reported[0].Cols);
        Assert.True(reported[2].Rows < reported[0].Rows);
    }
}

```

---

## 6. Recommended Packages & Diagnostic Tools

* **Testing & Headless Verification Packages:**
* `Avalonia.Headless.XUnit` (`12.1.6`) + `Avalonia.Skia` (`12.1.6`) + `xunit.v3` (`3.2.2`) — deterministic layout, font metric, and visual-tree attachment tests on Windows and Linux CI without a physical display.


* `Microsoft.CodeAnalysis.PublicApiAnalyzers` (`3.11.0`) — tracks `TerminalBridge` / `TerminalControl` public API additions (`ViewportSize`, `SizeGeneration`, `RequestViewportSync`) in `PublicAPI.Unshipped.txt`.


* **Host / PTY Integration & Debugging Tools:**
* **Avalonia DevTools (`F12` / `this.AttachDevTools()`):** Inspect `TerminalControl.Bounds`, `DesiredSize`, and `VisualRoot.RenderScaling` live inside `CsSshClient` at connect time to verify whether `MeasureOverride` or a parent `TabControl`/`DockPanel` is holding `0x0` or `80x24` bounds.
* **Remote PTY Dimension Probes:** Run `stty size` (outputs `<rows> <cols>`) or `python3 -c 'import os; print(os.get_terminal_size())'` immediately upon SSH login before touching the window; if `stty size` prints `24 80` while `bridge.CurrentViewport` shows the narrower pane size, the host's `CreateShellStream` / `ChangeWindowSize` path missed the initial `SizeGeneration`.
* **Local ConPTY / Unix PTY Smoke Harness (`Pty.Net` / `Windows ConPTY`):** Optional integration test package for verifying end-to-end `TerminalBridge` $\rightarrow$ real OS PTY `TIOCGWINSZ` propagation on Windows (`CsSshClient` target OS) without requiring a live SSH server.
