# WinForms `SKControl` Terminal Control — IME, Key Routing, DPI & Focus Architecture

A native WinForms [`SKControl`](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skcontrol?view=skiasharp-views) frontend eliminates the dual-framework focus desync behind Avalonia-in-WinForms modal-dialog bugs by collapsing Win32 HWND focus, WinForms `ActiveControl` tracking, and terminal input into a single message loop. The hardest engineering trap is **IME double-delivery**: leaving `GCS_RESULTSTR` set when forwarding `WM_IME_COMPOSITION` to `DefWindowProc` causes Windows to synthesize fallback `WM_IME_CHAR` → `PostMessage(WM_CHAR)` messages, duplicating committed CJK text—especially on standalone `Shift` commits ([Avalonia #20036](https://github.com/AvaloniaUI/Avalonia/issues/20036), [UniGetUI #5819](https://github.com/Devolutions/UniGetUI/issues/5819)).

The minimal, robust design pairs **early `GCS_RESULTSTR` consumption** (clearing the flag or returning early before `DefWindowProc`), **`IsInputKey` + `WM_GETDLGCODE` + narrow `ProcessCmdKey` overrides** (routing navigation/Tab/Enter/Alt/F10 cleanly without breaking IME), a **16 ms WinForms UI `Timer` polling `TerminalBridge`'s dirty flag** (eliminating cross-thread `BeginInvoke` storms and dispose races), and **`SKControl` pinned to `SkiaSharp.Views.WindowsForms 3.119.4`** if sharing `AssemblyLoadContext.Default` with Avalonia 12 (or `4.159.0` if standalone).

---

## 1. Direct Answers to Research Questions (Q1–Q5)

### Q1 — Message & Key Routing (`WndProc`, `IsInputKey`, `IsInputChar`, `ProcessCmdKey`, `PreProcessMessage`)

**Override the specialized WinForms hooks rather than replacing `PreProcessMessage`:** Microsoft's [`Control.PreProcessMessage(ref Message msg)`](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.preprocessmessage) contract processes `WM_KEYDOWN`, `WM_SYSKEYDOWN`, `WM_CHAR`, and `WM_SYSCHAR` and explicitly recommends overriding `IsInputKey`, `IsInputChar`, `ProcessCmdKey`, `ProcessDialogChar`, or `ProcessDialogKey` instead of raw `PreProcessMessage`.

* **`WM_GETDLGCODE` (`0x0087`) in `WndProc`:** Return `DLGC_WANTARROWS (0x0001) | DLGC_WANTTAB (0x0002) | DLGC_WANTALLKEYS (0x0004) | DLGC_WANTCHARS (0x0080)` ([Win32 `WM_GETDLGCODE`](https://learn.microsoft.com/en-us/windows/win32/dlgbox/wm-getdlgcode)) so WinForms/Win32 dialog hosts (including `DockPanelSuite` and modal wrappers) hand arrows, `Tab`, `Enter`, `Esc`, and character keys to the terminal instead of moving dialog focus.
* **`IsInputKey(Keys keyData)`:** Return `true` for navigation/control keys that must reach `OnKeyDown`/`WndProc` as terminal input: `Up`, `Down`, `Left`, `Right`, `Tab` (and `Shift+Tab`), `Enter`, `Escape`, `Home`, `End`, `PageUp`, `PageDown`, `Insert`, `Delete`, and `Back`, plus `Ctrl`/`Alt` combinations (excluding host-reserved shortcuts if your host owns any).
* **`IsInputChar(char charCode)`:** Return `true` unconditionally when focused (or for everything except explicitly reserved host mnemonics), preventing WinForms from treating printable characters or `Tab`/`Enter`/`Esc` as dialog mnemonics (`ProcessDialogChar`).
* **`ProcessCmdKey(ref Message msg, Keys keyData)`:** Use this *only* to intercept keys that a parent `MenuStrip`/`ToolStrip` or `DockPanelSuite` mnemonic handler would steal *before* `IsInputKey` runs—notably `F10` (`WM_SYSKEYDOWN`, [Microsoft Learn `WM_SYSKEYDOWN`](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-syskeydown)), `Alt+F`/`Alt+B`/`Alt+D` (readline Meta shortcuts when Alt-as-ESC is enabled), `Ctrl+Tab`/`Ctrl+Shift+Tab` (only if the terminal should receive them instead of switching host tabs), and terminal clipboard chords (`Ctrl+Shift+C` / `Ctrl+Shift+V` / `Shift+Insert`). **Never swallow keys when `VK_PROCESSKEY` (`0xE5`) is active**, and let normal printable keys fall through so [`TranslateMessage`](https://learn.microsoft.com/pl-pl/windows/win32/api/winuser/nf-winuser-translatemessage) generates `WM_CHAR` / `WM_DEADCHAR` / IME messages.
* **Control keys vs. `WM_CHAR` (no double-send):**
  * Handle **non-printable / VT-sequence keys** (`Up`/`Down`/`Left`/`Right`, `Home`/`End`, `PgUp`/`PgDn`, `Insert`/`Delete`, `F1`–`F12`, `Escape`, `Tab`, `Back`, `Enter`, and `Ctrl+<key>` / `Alt+<key>` combos) in **`OnKeyDown` / `WM_KEYDOWN` / `WM_SYSKEYDOWN`**. Skip any `WM_KEYDOWN` where `wParam == VK_PROCESSKEY (0xE5)` ([Virtual-Key Codes](https://learn.microsoft.com/en-us/windows/win32/inputdev/virtual-key-codes)), because that keystroke belongs to the active IME.
  * When `OnKeyDown` emits a VT sequence for a key that *also* generates a `WM_CHAR` (e.g., `Enter` → `\r`, `Back` → `\x7f`, `Tab` → `\t`, `Esc` → `\x1b`, `Ctrl+A..Z` → `0x01..0x1A`), filter control codepoints (`ch < 0x20 || ch == 0x7F`) in `WM_CHAR` so they are never sent twice.
  * Handle **dead keys** (`WM_DEADCHAR` / `WM_SYSDEADCHAR`): do not emit anything on `WM_DEADCHAR`—let `TranslateMessage` compose the next keystroke and deliver the final accented character via `WM_CHAR`.
  * Handle **UTF-16 surrogate pairs** in `WM_CHAR`: `WM_CHAR` delivers UTF-16 code units, not full Unicode scalar values ([vim#2800](https://github.com/vim/vim/issues/2800)). Buffer a high surrogate (`0xD800..0xDBFF`) until the matching low surrogate (`0xDC00..0xDFFF`) arrives, combine via `char.ConvertToUtf32` (or `new Rune(hi, lo)`), and encode to UTF-8. If an unrelated non-low-surrogate arrives next, discard the dangling high surrogate and process the new message normally.
* **Distinguishing normal `WM_CHAR` vs. IME-committed text:**
  * Do **not** rely on a `_ignoreWmChar` boolean cleared on `WM_KEYUP`—that is the exact bug that duplicates Chinese IME commits when the user taps standalone `Shift` ([Avalonia #20036](https://github.com/AvaloniaUI/Avalonia/issues/20036)).
  * Instead, consume `GCS_RESULTSTR` directly in `WM_IME_COMPOSITION` and **strip `GCS_RESULTSTR` from `m.LParam`** (or return without calling `base.WndProc` when `GCS_COMPSTR` is absent). `DefWindowProc` then never synthesizes fallback `WM_IME_CHAR` → `WM_CHAR` messages for the committed string, so every `WM_CHAR` that reaches `WndProc` is genuinely non-IME keyboard input.

---

### Q2 — Minimal Correct `WM_IME_*` Composition Pattern

* **Messages & constants:**
  * `WM_IME_STARTCOMPOSITION = 0x010D`, `WM_IME_ENDCOMPOSITION = 0x010E`, `WM_IME_COMPOSITION = 0x010F` ([Windows Messages](https://gist.github.com/amgine/2395987))
  * `WM_IME_SETCONTEXT = 0x0281`, `WM_IME_CHAR = 0x0286` ([StackOverflow custom control IME breakdown](https://stackoverflow.com/questions/3287180/putting-ime-in-a-custom-text-box-derived-from-control), [`WM_IME_CHAR`](https://learn.microsoft.com/pl-pl/windows/win32/intl/wm-ime-char))
  * `GCS_COMPSTR = 0x0008`, `GCS_CURSORPOS = 0x0080`, `GCS_RESULTREADSTR = 0x0200`, `GCS_RESULTSTR = 0x0800` ([Avalonia `UnmanagedMethods.cs`](https://github.com/AvaloniaUI/Avalonia/blob/master/src/Windows/Avalonia.Win32/Interop/UnmanagedMethods.cs), [gio internal windows](https://pkg.go.dev/gioui.org/app/internal/windows))
  * `CFS_POINT = 0x0002`, `CFS_FORCE_POSITION = 0x0020`, `CFS_CANDIDATEPOS = 0x0040`, `CFS_EXCLUDE = 0x0080` ([`imm.h`](https://github.com/chewing/windows-chewing/blob/master/ChewingIME/imm.h))
  * `ISC_SHOWUICOMPOSITIONWINDOW = 0x80000000` ([`imm.h`](https://github.com/xtuml/packaging/blob/master/features/org.xtuml.bp.MinGW/win32.all/MinGW/include/imm.h), [ReactOS `edit.c`](https://doxygen.reactos.org/d0/dbb/win32ss_2user_2user32_2controls_2edit_8c_source.html))
* **`HIMC` lifecycle & UTF-16 byte sizing:**
  * Always pair `ImmGetContext(hWnd)` with `ImmReleaseContext(hWnd, hImc)` in a `try`/`finally` ([`ImmReleaseContext`](https://learn.microsoft.com/en-us/windows/win32/api/imm/nf-imm-immreleasecontext)). Check `hImc != 0` before calling any `Imm*` function.
  * Per Microsoft's [`ImmGetCompositionStringW`](https://learn.microsoft.com/en-us/windows/win32/api/imm/nf-imm-immgetcompositionstringw) contract, `dwBufLen` and the return value are **always in bytes, even for UTF-16 Unicode strings**. Call once with `lpBuf = null, dwBufLen = 0` to query the required byte length; treat any negative return value (`IMM_ERROR_NODATA` / `IMM_ERROR_GENERAL`) or `0` as "no data." Allocate (or rent from `ArrayPool<byte>.Shared`) at least `byteLen` bytes, read again, validate `bytesRead > 0`, and decode with `Encoding.Unicode.GetString(buffer, 0, bytesRead)`.
  * For `GCS_CURSORPOS`, pass `lpBuf = null, dwBufLen = 0`; the non-negative return value is the cursor offset within the composition string.
* **Never gate `GCS_RESULTSTR` on `_isComposing`:** Some IMM32 IMEs emit `WM_IME_COMPOSITION` with `GCS_RESULTSTR` immediately followed by `WM_IME_ENDCOMPOSITION` with **no preceding `WM_IME_STARTCOMPOSITION`** ([Avalonia #23348](https://github.com/AvaloniaUI/Avalonia/issues/23348)). Always read `GCS_RESULTSTR` whenever `(lParam & GCS_RESULTSTR) != 0`.
* **`DefWindowProc` vs. consuming (Phase 1 vs. Phase 2):**
  * **Phase 1 (MVP — OS composition window + committed CJK text):** On `WM_IME_STARTCOMPOSITION`, call [`ImmSetCompositionWindow`](https://learn.microsoft.com/en-us/windows/win32/api/immdev/nf-immdev-immsetcompositionwindow) with a [`COMPOSITIONFORM`](https://learn.microsoft.com/en-us/windows/win32/api/imm/ns-imm-compositionform) (`dwStyle = CFS_POINT` or `CFS_FORCE_POSITION`, `ptCurrentPos` set to the terminal cursor's client **physical pixel** position), then pass to `base.WndProc(ref m)` so Windows positions its native composition UI at the cursor. On `WM_IME_COMPOSITION`, read and commit `GCS_RESULTSTR` immediately; **if `GCS_COMPSTR` is not also set, return immediately without calling `base.WndProc`** (eliminating `DefWindowProc`'s fallback `WM_IME_CHAR` → `WM_CHAR`). If `GCS_COMPSTR` *is* also set in the same message, mask out `GCS_RESULTSTR` from `m.LParam` before calling `base.WndProc(ref m)` so the OS keeps updating its composition window without emitting duplicate committed chars.
  * **Phase 2 (Custom inline Skia preedit overlay later):** Strip `ISC_SHOWUICOMPOSITIONWINDOW` from `m.LParam` on `WM_IME_SETCONTEXT` before calling `base.WndProc(ref m)` (matching native Win32 `Edit` in [ReactOS `edit.c`](https://doxygen.reactos.org/d0/dbb/win32ss_2user_2user32_2controls_2edit_8c_source.html)), consume `WM_IME_STARTCOMPOSITION` / `WM_IME_COMPOSITION` / `WM_IME_ENDCOMPOSITION` directly without forwarding to `DefWindowProc`, extract `GCS_COMPSTR` + `GCS_CURSORPOS`, and draw the preedit overlay inside `OnPaintSurface`. Keep calling `ImmSetCompositionWindow` (or `CFS_EXCLUDE` / `CFS_CANDIDATEPOS`) so the IME candidate popup stays anchored beneath the active cell.
* **Encoding committed text:** Convert the UTF-16 string from `GCS_RESULTSTR` to UTF-8 via `Encoding.UTF8.GetBytes(...)` and send it through `ITerminalTransport.Send(...)` as raw UTF-8.

---

### Q3 — Rendering, Invalidation, Flicker & High-DPI on `SKControl`

* **`SKControl` internals & `ControlStyles`:** `SKControl` renders into a 32-bit premultiplied GDI+ `Bitmap` whose locked bits back an `SKSurface`, then blits via `DrawImageUnscaled` in `OnPaint` ([SwiftDotNet WinForms backend notes](https://github.com/shinyorg/SwiftDotNet/blob/main/docs/backends/winforms.md), [MissionPlanner shim](https://github.com/ArduPilot/MissionPlanner/blob/master/ZZZLibShims.cs)). Set:
  ```csharp
  SetStyle(
      ControlStyles.UserPaint |
      ControlStyles.AllPaintingInWmPaint |
      ControlStyles.OptimizedDoubleBuffer |
      ControlStyles.ResizeRedraw |
      ControlStyles.Selectable,
      true);
  ```
  and override `OnPaintBackground(PaintEventArgs e)` as a no-op (since Pass 1 clears the entire Skia surface). `OptimizedDoubleBuffer` is safe alongside `SKControl` and suppresses flicker for any non-Skia overlays/borders.
* **`Invalidate()` vs. `Refresh()`:** Always use **`Invalidate()`** (async, coalesced `WM_PAINT` message) driven by a ~16 ms (`~60 Hz`) dirty-flag `System.Windows.Forms.Timer` rather than **`Refresh()`** (synchronous redraw blocking the UI message loop) ([MSDN Dirty Rectangles](https://learn.microsoft.com/en-us/archive/msdn-magazine/2006/september/%7B-end-bracket-%7D-dirty-rectangles)). Call `Invalidate()` immediately only for resize, DPI change, cursor blink toggle, focus change, or user scroll/selection drag when crisp single-frame response matters.
* **Skia render contract in `OnPaintSurface(SKPaintSurfaceEventArgs e)`:**
  * Guard `e.Info.Width <= 0 || e.Info.Height <= 0` and WinForms design mode—including ancestor controls (`Control.IsAncestorSiteInDesignMode`, because `SKControl` itself only checks its own site: [mono/SkiaSharp #3643](https://github.com/mono/skiasharp/issues/3643)).
  * Acquire the `TerminalBridge` lock around `SkiaTerminalRenderer.Render(canvas, terminal, snapshot)`, clear the **entire** surface (`e.Info.Width × e.Info.Height`, not just `cols * cellWidth`) so narrow-resize fractional gutters never keep stale glyphs, call `e.Surface.Canvas.Flush()` ([`SKControl.xml`](https://github.com/mono/SkiaSharp-API-docs/blob/main/SkiaSharpAPI/SkiaSharp.Views.Desktop/SKControl.xml)), and call `base.OnPaintSurface(e)`.
* **`SKControl` vs. `SKGLControl` & SkiaSharp version pin:**
  * Stay on **`SKControl`** (CPU raster) for MVP: deterministic monospace/box-drawing rendering, zero OpenTK `GLControl` context loss across RDP/Citrix/VMs or `DockPanelSuite` float/redock, and no OpenGL airspace glitches. [`SKGLControl`](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skglcontrol?view=skiasharp-views) also has known OpenGL multi-monitor DPI quirks ([mono/SkiaSharp #1553](https://github.com/mono/SkiaSharp/issues/1553)).
  * **NuGet version:** As of December 2026, `SkiaSharp.Views.WindowsForms` has both **`3.119.4`** (May 2026) and **`4.159.0`** (Dec 3, 2026) ([package listing](https://nuget.sieraglobal.com/packages/skiasharp.views.windowsforms/4.157.0)). **Pin `3.119.4`** if any plugin or library in the same `AssemblyLoadContext.Default` uses Avalonia 12 (`>= 3.119.4`), because `4.x` breaks `SKPaint` text/font APIs in favor of `SKFont`.
* **High-DPI / Per-Monitor DPI v2:** Under `PerMonitorV2` (modern .NET 8/10+, *not* reliably supported on .NET Framework), Windows stops bitmap-scaling the window and sends DPI change notifications to both top-level and child windows ([Microsoft Q&A #5886733](https://learn.microsoft.com/en-us/answers/questions/5886733/incorrect-dpi-scaling-in-winforms-custom-control-w)). `SKControl`'s `CanvasSize` / `e.Info` reflect physical pixel dimensions, so render in **physical pixels** with `dpiScale = DeviceDpi / 96f` (never let GDI+ `Graphics` auto-scale on top of Skia), and verify `DeviceDpi` is refreshed cleanly on monitor transitions ([DevComm #931008](https://developercommunity.visualstudio.com/content/problem/931008/devicedpi-not-updated-based-on-current-screen.html)).

---

### Q4 — Focus & Per-Monitor DPI v2 Behavior

* **Focus & selectability:**
  * Enable `ControlStyles.Selectable` and `TabStop = true`.
  * Override `OnMouseDown` to call `Focus()` on click (left/right/middle) so clicking inside the terminal immediately takes Win32 keyboard focus.
  * Override `OnGotFocus` / `OnLostFocus` to (a) emit DECSET `1004` focus-in (`\x1b[I`) / focus-out (`\x1b[O`) sequences when enabled on the terminal, (b) toggle cursor visibility/hollow-box state and blink timer, (c) clear stale high-surrogate/modifier latches on focus loss, and (d) update the IME composition window position when regaining focus during an active session.
  * Because `TerminalControl` is a single native `System.Windows.Forms.Control` HWND (no reparented Avalonia `EmbeddableControlRoot`), WinForms' `ContainerControl.ActiveControl` and `DockPanelSuite` restore focus natively after `MessageBox` / `OpenFileDialog` / `SaveFileDialog` closes.
* **IME opt-in on custom `Control`:** Check [`Control.CanEnableIme` and `Control.DefaultImeMode`](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control?view=windowsdesktop-11.0); override `DefaultImeMode => ImeMode.On` (or expose host-controlled `ImeMode`) and ensure `CanEnableIme` returns `true` so WinForms attaches the IME context when focused.
* **DPI change handling (`OnDpiChangedAfterParent`, `Form.DpiChanged`, `DeviceDpi`):**
  * Recompute cell metrics inside `OnHandleCreated`, `OnFontChanged`, and **`OnDpiChangedAfterParent(EventArgs e)`** using `scale = DeviceDpi / 96f` (e.g., `fontSizePx = baseFontSizeDip * scale`). Also hook the enclosing `Form.DpiChanged` as a defensive fallback if a `DockPanelSuite` reparenting path skips child notifications (deduplicated by caching `_lastDpi` and comparing against `DeviceDpi`).
  * Recompute `cols = Math.Max(2, widthPx / cellWidthPx)` and `rows = Math.Max(1, heightPx / cellHeightPx)` from `e.Info` / `ClientSize` (physical pixels in `PerMonitorV2`), **ignoring degenerate `< cellWidth || < cellHeight` sizes** (minimized/collapsed splitters). Call `bridge.NotifyViewportResized(cols, rows, widthPx, heightPx)` only when dimensions actually changed, then reposition the IME composition window and `Invalidate()`.

---

### Q5 — Minimal `XtermSharp.Net.WinForms` Class Structure & Thread Marshaling

Mirror `XtermSharp.Net.Avalonia`'s separation of concerns while keeping everything idiomatic WinForms and free of Avalonia dependencies:

* **`TerminalControl : SKControl`** — UI host: `ControlStyles`, `WM_GETDLGCODE`, `IsInputKey`/`IsInputChar`/`ProcessCmdKey`, mouse/wheel/selection/clipboard hooks, `VScrollBar` (or sibling panel wrapping `TerminalControl` + `VScrollBar` inside a `UserControl` / `ContainerControl` if you prefer WinForms designer docking), ~16 ms dirty-flag `Timer`, cursor blink `Timer`, `OnPaintSurface`, `OnResize`, `OnDpiChangedAfterParent`, and clean `Dispose`.
* **Shared `TerminalBridge`** — Reuse directly from your core/bridge layer (not Avalonia-coupled): holds `_syncLock`, `Terminal`, `ITerminalTransport`, `RenderGeneration`, volatile `_isDirty`, `NotifyViewportResized(...)`, `FeedBytes(...)`, selection/clipboard/search helpers.
* **`WinFormsKeyMapper`** — Pure stateless mapper `(Keys keyData, bool appCursorKeys, bool newLineMode, bool altAsEsc) -> ReadOnlySpan<byte>` (shared VT encoding table where possible, zero UI dependencies so it is 100% unit-testable without an HWND).
* **`WinFormsImeHandler`** — Internal helper owned by `TerminalControl`: handles `WM_IME_SETCONTEXT`, `WM_IME_STARTCOMPOSITION`, `WM_IME_COMPOSITION`, `WM_IME_ENDCOMPOSITION`, `WM_IME_CHAR`, `ImmGetContext`/`ImmReleaseContext`, `ImmGetCompositionStringW` (UTF-16 byte sizing), `ImmSetCompositionWindow` (`COMPOSITIONFORM`), and Phase 2 preedit state (`PreeditText`, `PreeditCursorPos`).
* **Transport callback → UI thread marshaling:**
  * **Do not call `Control.Invoke` or `Control.BeginInvoke` per `DataReceived` chunk** from the background SSH/PTY/echo thread—`Invoke` risks deadlocks on shutdown/lock ordering, and checking `IsDisposed` / `Disposing` / `IsHandleCreated` before `BeginInvoke` still has an inherent race window throwing `ObjectDisposedException` ([StackOverflow #1364116](https://stackoverflow.com/questions/1364116/avoiding-the-woes-of-invoke-begininvoke-in-cross-thread-winform-event-handling)).
  * **Recommended pattern:** Inside `ITerminalTransport.DataReceived` (background thread), check a `volatile bool _disposed` flag, acquire `_bridge.AcquireLock()` (only briefly to parse bytes into `Terminal` via `Feed` and call `_bridge.MarkDirty()`), and return immediately. Let the UI-thread **16 ms WinForms `Timer`** poll `_bridge.ConsumeDirty()` and call `Invalidate()`. Zero cross-thread handle access, zero `ObjectDisposedException` races, automatic frame coalescing under heavy output (`cat` / `yes`), and trivial teardown (`Stop()` timer → detach transport → dispose bridge).
  * Marshal only **rare discrete UI events** (e.g., terminal title changed, bell, OSC 52 clipboard request, disconnected banner) via `SynchronizationContext.Post` or a `TryBeginInvoke` wrapper catching `ObjectDisposedException` / `InvalidOperationException`.

---

## 2. Recommended Minimal Code Shape

```csharp
using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Windows.Forms;
using SkiaSharp.Views.Desktop;

namespace XtermSharp.Net.WinForms;

[SupportedOSPlatform("windows")]
public sealed class TerminalControl : SKControl
{
    private const int WmGetDlgCode = 0x0087;
    private const int DlgcWantArrows = 0x0001;
    private const int DlgcWantTab = 0x0002;
    private const int DlgcWantAllKeys = 0x0004;
    private const int DlgcWantChars = 0x0080;

    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int WmChar = 0x0102;
    private const int WmDeadChar = 0x0103;
    private const int WmSysChar = 0x0106;
    private const int WmSysDeadChar = 0x0107;
    private const int VkProcessKey = 0xE5;

    private readonly TerminalBridge _bridge;
    private readonly SkiaTerminalRenderer _renderer;
    private readonly WinFormsImeHandler _ime;
    private readonly System.Windows.Forms.Timer _paintTimer;
    private readonly System.Windows.Forms.Timer _blinkTimer;

    private char? _pendingHighSurrogate;
    private bool _suppressNextSysChar;
    private bool _cursorBlinkOn = true;
    private int _lastDpi;
    private int _cellWidthPx = 8;
    private int _cellHeightPx = 16;

    public TerminalControl(TerminalBridge bridge, SkiaTerminalRenderer renderer)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        _renderer = renderer ?? throw new ArgumentNullException(nameof(renderer));
        _ime = new WinFormsImeHandler(this, CommitImeText, GetCursorClientPixelPos);

        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        TabStop = true;

        _paintTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _paintTimer.Tick += (_, _) =>
        {
            if (_bridge.ConsumeDirty())
                Invalidate();
        };

        _blinkTimer = new System.Windows.Forms.Timer { Interval = 530 };
        _blinkTimer.Tick += (_, _) =>
        {
            if (!Focused) return;
            _cursorBlinkOn = !_cursorBlinkOn;
            _bridge.MarkDirty();
        };
    }

    protected override ImeMode DefaultImeMode => ImeMode.On;

    protected override bool CanEnableIme => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (IsInDesignMode()) return;
        UpdateMetricsAndResize();
        _paintTimer.Start();
        _blinkTimer.Start();
    }

    protected override void OnHandleDestroyed(EventArgs e)
    {
        _paintTimer.Stop();
        _blinkTimer.Stop();
        base.OnHandleDestroyed(e);
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        // Pass 1 in SkiaTerminalRenderer clears the entire surface; skip GDI+ erase to prevent flicker.
    }

    protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
    {
        if (IsInDesignMode() || e.Info.Width <= 0 || e.Info.Height <= 0)
        {
            base.OnPaintSurface(e);
            return;
        }

        var canvas = e.Surface.Canvas;
        lock (_bridge.AcquireLock())
        {
            var snapshot = _bridge.BuildSnapshot(_cursorBlinkOn && Focused, _ime.PreeditText, _ime.PreeditCursorPos);
            _renderer.Render(canvas, _bridge.Terminal, snapshot);
        }

        canvas.Flush();
        base.OnPaintSurface(e);
    }

    protected override bool IsInputKey(Keys keyData)
    {
        Keys key = keyData & Keys.KeyCode;
        return key is Keys.Up or Keys.Down or Keys.Left or Keys.Right
            or Keys.Tab or Keys.Enter or Keys.Escape
            or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
            or Keys.Insert or Keys.Delete or Keys.Back
            || base.IsInputKey(keyData);
    }

    protected override bool IsInputChar(char charCode) => true;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Do not intercept keys while the IME is composing.
        if (msg.Msg is WmKeyDown or WmSysKeyDown && unchecked((int)msg.WParam & 0xFFFF) == VkProcessKey)
            return false;

        if (keyData == (Keys.Control | Keys.Shift | Keys.C)) { CopySelection(); return true; }
        if (keyData == (Keys.Control | Keys.Shift | Keys.V) || keyData == (Keys.Shift | Keys.Insert)) { PasteClipboard(); return true; }
        if (keyData == Keys.F10 || WinFormsKeyMapper.IsMetaCandidate(keyData))
        {
            if (SendMappedKey(keyData))
            {
                if (msg.Msg == WmSysKeyDown) _suppressNextSysChar = true;
                return true;
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmGetDlgCode)
        {
            m.Result = (nint)(DlgcWantArrows | DlgcWantTab | DlgcWantAllKeys | DlgcWantChars);
            return;
        }

        if (_ime.TryProcessMessage(ref m))
            return;

        switch (m.Msg)
        {
            case WmKeyDown:
            case WmSysKeyDown:
                int vk = unchecked((int)m.WParam & 0xFFFF);
                if (vk == VkProcessKey)
                    return; // IME owns this keystroke.
                if (TryHandleKeyDown((Keys)vk | ModifierKeys))
                {
                    if (m.Msg == WmSysKeyDown) _suppressNextSysChar = true;
                    return;
                }
                break;

            case WmDeadChar:
            case WmSysDeadChar:
                return; // Wait for TranslateMessage to deliver composed WM_CHAR.

            case WmChar:
                HandleWmChar((char)((nuint)m.WParam & 0xFFFF));
                return;

            case WmSysChar:
                if (_suppressNextSysChar)
                {
                    _suppressNextSysChar = false;
                    return;
                }
                break;
        }

        base.WndProc(ref m);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (!IsInDesignMode() && IsHandleCreated)
            UpdateMetricsAndResize();
    }

    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        RefreshDpiMetrics();
    }

    public void RefreshDpiMetrics()
    {
        if (!IsInDesignMode() && IsHandleCreated && DeviceDpi != _lastDpi)
            UpdateMetricsAndResize();
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _cursorBlinkOn = true;
        _ime.UpdateCompositionPosition();
        _bridge.SendFocusEvent(focused: true);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _pendingHighSurrogate = null;
        _suppressNextSysChar = false;
        _bridge.SendFocusEvent(focused: false);
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        Focus();
        base.OnMouseDown(e);
    }

    private void HandleWmChar(char ch)
    {
        if (char.IsHighSurrogate(ch))
        {
            _pendingHighSurrogate = ch;
            return;
        }

        string text;
        if (char.IsLowSurrogate(ch) && _pendingHighSurrogate is char hi)
        {
            _pendingHighSurrogate = null;
            text = new string([hi, ch]);
        }
        else
        {
            _pendingHighSurrogate = null;
            if (ch < 0x20 || ch == 0x7F)
                return;
            text = ch.ToString();
        }

        SendUtf8(text);
    }

    private bool TryHandleKeyDown(Keys keyData) => SendMappedKey(keyData);

    private bool SendMappedKey(Keys keyData)
    {
        byte[]? bytes = WinFormsKeyMapper.Map(keyData, _bridge.ApplicationCursorKeys, _bridge.NewLineMode);
        if (bytes is null) return false;
        _bridge.SendBytes(bytes);
        return true;
    }

    private void CommitImeText(string text)
    {
        _pendingHighSurrogate = null;
        SendUtf8(text);
        _ime.UpdateCompositionPosition();
    }

    private void SendUtf8(string text)
    {
        int maxBytes = Encoding.UTF8.GetMaxByteCount(text.Length);
        byte[] rented = ArrayPool<byte>.Shared.Rent(maxBytes);
        try
        {
            int written = Encoding.UTF8.GetBytes(text.AsSpan(), rented);
            _bridge.SendBytes(rented.AsSpan(0, written));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    private void UpdateMetricsAndResize()
    {
        int dpi = DeviceDpi > 0 ? DeviceDpi : 96;
        _lastDpi = dpi;
        float scale = dpi / 96f;

        lock (_bridge.AcquireLock())
        {
            (_cellWidthPx, _cellHeightPx) = _renderer.UpdateDpiScale(scale);
        }

        int w = ClientSize.Width;
        int h = ClientSize.Height;
        if (w < _cellWidthPx || h < _cellHeightPx)
            return;

        int cols = Math.Max(2, w / _cellWidthPx);
        int rows = Math.Max(1, h / _cellHeightPx);
        _bridge.NotifyViewportResized(cols, rows, w, h);
        _ime.UpdateCompositionPosition();
        Invalidate();
    }

    private (int X, int Y) GetCursorClientPixelPos()
    {
        lock (_bridge.AcquireLock())
        {
            var buf = _bridge.Terminal.Buffer;
            return (buf.X * _cellWidthPx, buf.Y * _cellHeightPx);
        }
    }

    private bool IsInDesignMode() => DesignMode || IsAncestorSiteInDesignMode;

    private void CopySelection()
    {
        string text;
        lock (_bridge.AcquireLock())
        {
            text = _bridge.GetSelectedText();
        }
        if (string.IsNullOrEmpty(text)) return;
        Clipboard.SetDataObject(text, copy: true, retryTimes: 5, retryDelay: 20);
    }

    private void PasteClipboard()
    {
        if (!Clipboard.ContainsText()) return;
        string raw;
        try { raw = Clipboard.GetText(TextDataFormat.UnicodeText); }
        catch (ExternalException) { return; }
        if (string.IsNullOrEmpty(raw)) return;

        string normalized = raw
            .Replace("\x1b[201~", string.Empty, StringComparison.Ordinal)
            .Replace("\r\n", "\r", StringComparison.Ordinal)
            .Replace('\n', '\r');

        bool bracketed;
        lock (_bridge.AcquireLock()) { bracketed = _bridge.IsBracketedPasteEnabled; }
        SendUtf8(bracketed ? $"\x1b[200~{normalized}\x1b[201~" : normalized);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _paintTimer.Dispose();
            _blinkTimer.Dispose();
        }
        base.Dispose(disposing);
    }
}

[SupportedOSPlatform("windows")]
internal sealed class WinFormsImeHandler(
    Control owner,
    Action<string> onCommit,
    Func<(int X, int Y)> getCaretPos)
{
    private const int WmImeSetContext = 0x0281;
    private const int WmImeStartComposition = 0x010D;
    private const int WmImeEndComposition = 0x010E;
    private const int WmImeComposition = 0x010F;
    private const int WmImeChar = 0x0286;

    private const uint GcsCompStr = 0x0008;
    private const uint GcsCursorPos = 0x0080;
    private const uint GcsResultStr = 0x0800;

    private const uint CfsPoint = 0x0002;
    private const uint CfsForcePosition = 0x0020;
    private const nint IscShowUiCompositionWindow = unchecked((nint)0x80000000);

    public string PreeditText { get; private set; } = string.Empty;
    public int PreeditCursorPos { get; private set; }
    public bool UseCustomPreeditOverlay { get; set; }

    public bool TryProcessMessage(ref Message m)
    {
        switch (m.Msg)
        {
            case WmImeSetContext:
                if (UseCustomPreeditOverlay)
                    m.LParam &= ~IscShowUiCompositionWindow;
                return false;

            case WmImeStartComposition:
                UpdateCompositionPosition();
                return UseCustomPreeditOverlay;

            case WmImeComposition:
                nint flags = m.LParam;
                bool hasResult = (flags & GcsResultStr) != 0;
                bool hasComp = (flags & GcsCompStr) != 0;

                nint hImc = ImmGetContext(owner.Handle);
                if (hImc != 0)
                {
                    try
                    {
                        if (hasResult)
                        {
                            string? committed = ReadCompositionString(hImc, GcsResultStr);
                            if (!string.IsNullOrEmpty(committed))
                                onCommit(committed);
                            PreeditText = string.Empty;
                            PreeditCursorPos = 0;
                        }

                        if (hasComp && UseCustomPreeditOverlay)
                        {
                            PreeditText = ReadCompositionString(hImc, GcsCompStr) ?? string.Empty;
                            int pos = ImmGetCompositionStringW(hImc, GcsCursorPos, null, 0);
                            PreeditCursorPos = pos >= 0 ? pos : PreeditText.Length;
                            owner.Invalidate();
                        }
                    }
                    finally
                    {
                        ImmReleaseContext(owner.Handle, hImc);
                    }
                }

                if (UseCustomPreeditOverlay)
                    return true;

                if (hasResult && !hasComp)
                    return true;

                if (hasResult)
                    m.LParam = flags & ~(nint)GcsResultStr;

                return false;

            case WmImeEndComposition:
                PreeditText = string.Empty;
                PreeditCursorPos = 0;
                if (UseCustomPreeditOverlay)
                    owner.Invalidate();
                return UseCustomPreeditOverlay;

            case WmImeChar:
                return true;

            default:
                return false;
        }
    }

    public void UpdateCompositionPosition()
    {
        if (!owner.IsHandleCreated) return;
        nint hImc = ImmGetContext(owner.Handle);
        if (hImc == 0) return;
        try
        {
            var (x, y) = getCaretPos();
            var form = new COMPOSITIONFORM
            {
                dwStyle = CfsPoint | CfsForcePosition,
                ptCurrentPos = new POINT { X = x, Y = y }
            };
            _ = ImmSetCompositionWindow(hImc, ref form);
        }
        finally
        {
            ImmReleaseContext(owner.Handle, hImc);
        }
    }

    private static string? ReadCompositionString(nint hImc, uint index)
    {
        int byteLen = ImmGetCompositionStringW(hImc, index, null, 0);
        if (byteLen <= 0) return null;

        byte[] buf = ArrayPool<byte>.Shared.Rent(byteLen);
        try
        {
            int bytesRead = ImmGetCompositionStringW(hImc, index, buf, (uint)byteLen);
            return bytesRead > 0 ? Encoding.Unicode.GetString(buf, 0, bytesRead) : null;
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buf);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct COMPOSITIONFORM { public uint dwStyle; public POINT ptCurrentPos; public RECT rcArea; }

    [DllImport("imm32.dll", ExactSpelling = true)]
    private static extern nint ImmGetContext(nint hWnd);

    [DllImport("imm32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ImmReleaseContext(nint hWnd, nint hImc);

    [DllImport("imm32.dll", ExactSpelling = true)]
    private static extern int ImmGetCompositionStringW(nint hImc, uint dwIndex, byte[]? lpBuf, uint dwBufLen);

    [DllImport("imm32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ImmSetCompositionWindow(nint hImc, ref COMPOSITIONFORM lpCompForm);
}
```

---

## 3. Complete `WinFormsKeyMapper` (VT Encoding + `AltGr` Safety)

```csharp
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Windows.Forms;

namespace XtermSharp.Net.WinForms;

[SupportedOSPlatform("windows")]
public static class WinFormsKeyMapper
{
    private const int VkRMenu = 0xA5;

    public static bool IsAltGrActive() => (GetKeyState(VkRMenu) & 0x8000) != 0;

    public static bool IsMetaCandidate(Keys keyData)
    {
        bool alt = (keyData & Keys.Alt) != 0;
        bool ctrl = (keyData & Keys.Control) != 0;
        if (!alt || ctrl || IsAltGrActive())
            return false;

        Keys key = keyData & Keys.KeyCode;
        return key is (>= Keys.A and <= Keys.Z) or (>= Keys.D0 and <= Keys.D9)
            or Keys.Back or Keys.Enter or Keys.Space or Keys.Tab or Keys.Escape;
    }

    public static byte[]? Map(
        Keys keyData,
        bool applicationCursorKeys,
        bool newLineMode,
        bool altSendsEscape = true)
    {
        Keys key = keyData & Keys.KeyCode;
        bool shift = (keyData & Keys.Shift) != 0;
        bool ctrl = (keyData & Keys.Control) != 0;
        bool alt = (keyData & Keys.Alt) != 0;

        if (alt && (ctrl || IsAltGrActive()))
            return null;

        int mod = 1 + (shift ? 1 : 0) + (alt ? 2 : 0) + (ctrl ? 4 : 0);

        char? cursorLetter = key switch
        {
            Keys.Up => 'A',
            Keys.Down => 'B',
            Keys.Right => 'C',
            Keys.Left => 'D',
            Keys.Home => 'H',
            Keys.End => 'F',
            _ => null
        };
        if (cursorLetter is char dir)
        {
            if (mod == 1)
                return applicationCursorKeys
                    ? [(byte)'\x1b', (byte)'O', (byte)dir]
                    : [(byte)'\x1b', (byte)'[', (byte)dir];
            return System.Text.Encoding.ASCII.GetBytes($"\x1b[1;{mod}{dir}");
        }

        int? tildeCode = key switch
        {
            Keys.Insert => 2,
            Keys.Delete => 3,
            Keys.PageUp => 5,
            Keys.PageDown => 6,
            Keys.F5 => 15,
            Keys.F6 => 17,
            Keys.F7 => 18,
            Keys.F8 => 19,
            Keys.F9 => 20,
            Keys.F10 => 21,
            Keys.F11 => 23,
            Keys.F12 => 24,
            _ => null
        };
        if (tildeCode is int code)
        {
            return mod == 1
                ? System.Text.Encoding.ASCII.GetBytes($"\x1b[{code}~")
                : System.Text.Encoding.ASCII.GetBytes($"\x1b[{code};{mod}~");
        }

        char? fnLetter = key switch
        {
            Keys.F1 => 'P',
            Keys.F2 => 'Q',
            Keys.F3 => 'R',
            Keys.F4 => 'S',
            _ => null
        };
        if (fnLetter is char fn)
        {
            return mod == 1
                ? [(byte)'\x1b', (byte)'O', (byte)fn]
                : System.Text.Encoding.ASCII.GetBytes($"\x1b[1;{mod}{fn}");
        }

        switch (key)
        {
            case Keys.Escape:
                return alt && altSendsEscape ? [0x1B, 0x1B] : [0x1B];
            case Keys.Tab:
                if (shift && !ctrl && !alt) return [0x1B, (byte)'[', (byte)'Z'];
                return alt && altSendsEscape ? [0x1B, (byte)'\t'] : [(byte)'\t'];
            case Keys.Enter:
                if (alt && altSendsEscape) return [0x1B, (byte)'\r'];
                return newLineMode ? [(byte)'\r', (byte)'\n'] : [(byte)'\r'];
            case Keys.Back:
                if (alt && altSendsEscape) return [0x1B, 0x7F];
                return ctrl ? [0x08] : [0x7F];
        }

        if (ctrl && !alt)
        {
            if (key is >= Keys.A and <= Keys.Z)
                return [(byte)(key - Keys.A + 1)];

            return key switch
            {
                Keys.Space or Keys.D2 => [0x00],
                Keys.OemOpenBrackets => [0x1B],
                Keys.OemPipe => [0x1C],
                Keys.OemCloseBrackets => [0x1D],
                Keys.D6 => [0x1E],
                Keys.OemMinus or Keys.OemQuestion => [0x1F],
                _ => null
            };
        }

        if (alt && altSendsEscape)
        {
            if (key is >= Keys.A and <= Keys.Z)
            {
                char ch = shift ? (char)key : char.ToLowerInvariant((char)key);
                return [0x1B, (byte)ch];
            }
            if (key is >= Keys.D0 and <= Keys.D9 && !shift)
                return [0x1B, (byte)('0' + (key - Keys.D0))];
            if (key == Keys.Space)
                return [0x1B, (byte)' '];
        }

        return null;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetKeyState(int nVirtKey);
}
```

---

## 4. Race-by-Race Handling Matrix

| Race / Edge Case | Failure Mode Without Guard | Deterministic Handling |
| :--- | :--- | :--- |
| **IME commit (`GCS_RESULTSTR`) vs. `WM_CHAR`** | Forwarding `GCS_RESULTSTR` to `DefWindowProc` generates fallback `WM_IME_CHAR` → `WM_CHAR`, doubling committed text (especially on standalone `Shift` commits). | Consume `GCS_RESULTSTR` inside `WM_IME_COMPOSITION`, return `true` when `GCS_COMPSTR` is absent, or clear `GCS_RESULTSTR` from `m.LParam` before calling `base.WndProc`; swallow `WM_IME_CHAR`. |
| **IME commit with no `WM_IME_STARTCOMPOSITION`** | Gating `GCS_RESULTSTR` on `_isComposing == true` silently drops punctuation/commits from IMM32 IMEs (e.g. U+FF0C). | Always check `(m.LParam & GCS_RESULTSTR) != 0` unconditionally inside `WM_IME_COMPOSITION`. |
| **`VK_PROCESSKEY` vs. `WM_KEYDOWN`** | Control sends arrow/`Enter`/`Back` VT bytes while the IME is navigating its candidate popup. | Ignore `WM_KEYDOWN`/`WM_SYSKEYDOWN` when `wParam == 0xE5` (`VK_PROCESSKEY`) in both `ProcessCmdKey` and `WndProc`. |
| **AltGr (`Ctrl+Alt`) vs. Meta (`Alt+<key>`)** | Treating `Ctrl+Alt` as Meta/ESC swallows Polish/German/French characters (`ą`, `€`, `@`, `[`). | In `WinFormsKeyMapper`, exclude `Ctrl+Alt` and `VK_RMENU` (`IsAltGrActive()`) from Meta/ESC; guard `WM_SYSCHAR` with `_suppressNextSysChar`. |
| **Split UTF-16 surrogate pair in `WM_CHAR`** | Emoji / CJK Ext B sent as separate high + low surrogates becomes U+FFFD replacement bytes. | Latch `_pendingHighSurrogate`; combine with next low surrogate via `new string([hi, ch])` before UTF-8 encoding; clear on focus loss or non-low-surrogate. |
| **Paint vs. background `Terminal.Feed` lock** | `OnPaintSurface` reads tearing rows/cols while `DataReceived` mutates `BufferLine` or calls `Resize`. | Acquire `_bridge.AcquireLock()` around *both* `Feed`/`Resize` and `SkiaTerminalRenderer.Render`; read `Cols`/`Rows`/`ViewportY` strictly inside the lock. |
| **Resize vs. DPI change (`PerMonitorV2`)** | Dragging from 100% → 150% triggers `OnResize` before/after `OnDpiChangedAfterParent`, sending wrong intermediate `cols × rows` or stale cell metrics. | Recompute `_cellWidthPx/_cellHeightPx` from `DeviceDpi / 96f` before computing `cols`/`rows`; skip `< cellWidth || < cellHeight`; deduplicate `NotifyViewportResized` when `(cols, rows)` unchanged. |
| **Transport callback vs. `Control.Dispose`** | Background `DataReceived` checks `!IsDisposed` then calls `BeginInvoke`, racing with handle destruction and throwing `ObjectDisposedException`. | Never call `BeginInvoke` per chunk; write under `_bridge.AcquireLock()` + set `_isDirty`, and let the UI-thread 16 ms `Timer` poll `ConsumeDirty()`. Stop timers before disposing bridge. |
| **Modal dialog close inside `DockPanelSuite`** | Stale Avalonia focus latch drops typing after `OpenFileDialog`/`MessageBox` closes. | Single native WinForms `Control` HWND—no cross-framework focus bridge exists; `ActiveControl` restores focus directly to `TerminalControl`. |

---

## 5. Minimal Avalonia-Free `.csproj` & Echo Sample

### `src/XtermSharp.Net.WinForms/XtermSharp.Net.WinForms.csproj`

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0-windows</TargetFramework>
    <UseWindowsForms>true</UseWindowsForms>
    <Nullable>enable</Nullable>
    <ImplicitUsings>enable</ImplicitUsings>
    <IsTrimmable>false</IsTrimmable>
  </PropertyGroup>

  <ItemGroup>
    <ProjectReference Include="..\XtermSharp.Net\XtermSharp.Net.csproj" />
    <ProjectReference Include="..\XtermSharp.Net.Skia\XtermSharp.Net.Skia.csproj" />
    <ProjectReference Include="..\XtermSharp.Net.Fonts.Universal\XtermSharp.Net.Fonts.Universal.csproj" />
  </ItemGroup>

  <ItemGroup>
    <!-- Pin 3.119.4 if co-loaded with Avalonia 12 in mRemoteNG; 4.159.0 only if standalone. -->
    <PackageReference Include="SkiaSharp.Views.WindowsForms" Version="3.119.4" />
  </ItemGroup>
</Project>
```

### `samples/XtermSharp.Net.WinForms.Demo/Program.cs`

```csharp
using System.Text;
using System.Windows.Forms;
using XtermSharp.Net;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Rendering;

namespace XtermSharp.Net.WinForms.Demo;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var fontConfig = UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false);
        using var renderer = new SkiaTerminalRenderer(fontConfig, fontSize: 14f);
        var transport = new EchoTransport();

        var bridge = new WinFormsTerminalBridge(new TerminalOptions { Cols = 80, Rows = 24 });
        bridge.Attach(transport);

        var form = new Form { Text = "XtermSharp.Net WinForms Demo", Width = 1000, Height = 640 };
        var terminal = new TerminalControl(bridge, renderer) { Dock = DockStyle.Fill };
        form.Controls.Add(terminal);

        form.DpiChanged += (_, _) => terminal.RefreshDpiMetrics();
        form.Shown += (_, _) =>
        {
            transport.EmitBanner("Echo ready. Try CJK IME, Shift commit, AltGr, emoji, and PerMonitorV2 drag.\r\n");
            terminal.Focus();
        };

        Application.Run(form);
    }
}

internal sealed class EchoTransport : ITerminalTransport
{
    public event Action<ReadOnlyMemory<byte>>? DataReceived;
    public event Action? Disconnected;

    public void Send(ReadOnlySpan<byte> userInput)
    {
        byte[] copy = userInput.ToArray();
        if (copy.Length == 1 && copy[0] == (byte)'\r')
            copy = [(byte)'\r', (byte)'\n'];

        _ = Task.Run(() => DataReceived?.Invoke(copy));
    }

    public void Resize(int columns, int rows, int widthPixels, int heightPixels) { }

    public void EmitBanner(string text) => DataReceived?.Invoke(Encoding.UTF8.GetBytes(text));

    public void Close() => Disconnected?.Invoke();
}
```

---

## 6. Test Cases to Add

* **Unit tests (headless, no HWND required):**
  1. `WinFormsKeyMapper`: arrow keys in normal (`CSI A`) vs. DECCKM app-cursor (`SS3 A`) mode; `Enter` (`\r` vs `\r\n` under LNM); `Tab`/`Shift+Tab` (`\t` vs `\x1b[Z`); `Back` (`\x7f`); `Ctrl+A..Z`, `Ctrl+[` (`\x1b`), `F1..F12`, `Alt+B`/`Alt+F`, and **AltGr (`Ctrl+Alt+A`) returning `null`** so `WM_CHAR` emits `ą`.
  2. Surrogate-pair accumulator: valid `D83D DE00` → UTF-8 `F0 9F 98 80`; dangling high surrogate followed by `'a'` → drops lone surrogate, emits `'a'`; focus loss clears pending surrogate.
  3. `ImeResultParser` helper: zero byte length, negative error return (`IMM_ERROR_NODATA`), multi-code-unit CJK + surrogate UTF-16 byte length decoding.
  4. `TerminalBridge` resize & dirty coalescing: degenerate `0×0` ignored; concurrent background `Feed` + `ConsumeDirty` race stress; dispose-while-feeding does not throw.
* **Manual smoke checklist (Windows demo using echo transport):**
  1. Open `MessageBox`, `OpenFileDialog`, and `SaveFileDialog` while focused in terminal → dismiss with `Enter`/`Esc`/click → type immediately with zero lost keystrokes.
  2. Tab/arrows/`Enter`/`Esc`/`F10` in a nested `TabControl` + `MenuStrip` + `DockPanelSuite` host → none steal focus or open the File menu.
  3. High-speed flood output → UI remains responsive, no flicker, no partial trailing remnants when dragging window narrower/wider.
  4. Drag window across `100% ↔ 150% ↔ 200%` monitors (`PerMonitorV2`) → crisp text immediately, matching `cols × rows` readout.
  5. Test WinForms Visual Studio Designer hosting (`IsAncestorSiteInDesignMode`) and tab teardown during active output.
* **Windows IME test matrix:**
  1. **Microsoft Pinyin (Simplified Chinese):** commit with `Enter`, `Space`, `1`, standalone `Shift` tap (zero duplicate committed text), punctuation (`，`) with no prior `WM_IME_STARTCOMPOSITION`.
  2. **Microsoft IME (Japanese):** Hiragana → Kanji conversion with `Space` + arrows inside candidate list (arrows do *not* emit `CSI A/B`) → `Enter`.
  3. **Microsoft IME (Korean):** Hangul Jamo composition (`한`), click away mid-composition, click back, `Backspace` inside vs. outside composition.
  4. **European dead-key / AltGr layout (Polish Programmers / German):** `AltGr+A` (`ą`), `AltGr+E` (`ę`), dead-key `~` + `n` (`ñ`).
  5. **Emoji picker (`Win+.`):** multi-code-unit surrogate emoji (😀) echoed as valid UTF-8.

---

## 7. Architectural Corrections & Risks to Watch

* **`TerminalBridge` / `KeyMapper` ownership:** In `sokol-44/XtermSharp.Net`, both currently reside in `XtermSharp.Net.Avalonia`. Extract a shared platform-neutral bridge into `XtermSharp.Net` / `XtermSharp.Net.Hosting`, or add a thin `WinFormsTerminalBridge` in `XtermSharp.Net.WinForms` for zero-refactor MVP.
* **Target framework:** `SkiaSharp.Views.*` dropped `net8.0` at `3.119.4`; keep `XtermSharp.Net.WinForms` on `net10.0-windows` while leaving `XtermSharp.Net` / `XtermSharp.Net.Skia` multi-targeted.
* **SkiaSharp `3.119.4` vs. `4.159.0`:** Pin `3.119.4` if sharing `AssemblyLoadContext.Default` with Avalonia 12.
* **Phase 2 inline IME preedit:** Strip `ISC_SHOWUICOMPOSITIONWINDOW` on `WM_IME_SETCONTEXT`, pass `CFS_EXCLUDE` via `ImmSetCandidateWindow` so the candidate popup clears the active cell, and draw preedit using `SkiaTerminalRenderer`'s fallback chain without mutating `BufferLine`.
* **Additional tools:** Spy++ (`spyxx_amd64.exe`), `Microsoft.Windows.CsWin32`, and xUnit.

---

## 8. Links & Primary References

* **SkiaSharp & WinForms Controls:** [`SKControl`](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skcontrol?view=skiasharp-views) · [`SKGLControl`](https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skglcontrol?view=skiasharp-views) · [`SKControl.xml`](https://github.com/mono/SkiaSharp-API-docs/blob/main/SkiaSharpAPI/SkiaSharp.Views.Desktop/SKControl.xml) · [mono/SkiaSharp #1553](https://github.com/mono/SkiaSharp/issues/1553) · [mono/SkiaSharp #3643](https://github.com/mono/skiasharp/issues/3643) · [`SkiaSharp.Views.WindowsForms`](https://nuget.sieraglobal.com/packages/skiasharp.views.windowsforms/4.157.0) · [SwiftDotNet WinForms Skia backend](https://github.com/shinyorg/SwiftDotNet/blob/main/docs/backends/winforms.md) · [MissionPlanner shim](https://github.com/ArduPilot/MissionPlanner/blob/master/ZZZLibShims.cs)
* **Win32 IME / IMM32 APIs:** [`Processing the WM_IME_COMPOSITION Message`](https://learn.microsoft.com/en-us/windows/win32/intl/processing-the-wm-ime-composition-message) · [`ImmGetCompositionStringW`](https://learn.microsoft.com/en-us/windows/win32/api/imm/nf-imm-immgetcompositionstringw) · [`ImmReleaseContext`](https://learn.microsoft.com/en-us/windows/win32/api/imm/nf-imm-immreleasecontext) · [`ImmSetCompositionWindow`](https://learn.microsoft.com/en-us/windows/win32/api/immdev/nf-immdev-immsetcompositionwindow) · [`COMPOSITIONFORM`](https://learn.microsoft.com/en-us/windows/win32/api/imm/ns-imm-compositionform) · [`WM_IME_CHAR`](https://learn.microsoft.com/pl-pl/windows/win32/intl/wm-ime-char) · [`imm.h` (`CFS_*`)](https://github.com/chewing/windows-chewing/blob/master/ChewingIME/imm.h) · [`imm.h` (`ISC_SHOWUICOMPOSITIONWINDOW`)](https://github.com/xtuml/packaging/blob/master/features/org.xtuml.bp.MinGW/win32.all/MinGW/include/imm.h) · [ReactOS `edit.c`](https://doxygen.reactos.org/d0/dbb/win32ss_2user_2user32_2controls_2edit_8c_source.html) · [Avalonia `UnmanagedMethods.cs`](https://github.com/AvaloniaUI/Avalonia/blob/master/src/Windows/Avalonia.Win32/Interop/UnmanagedMethods.cs)
* **IME Double-Send & Surrogate Bugs:** [Avalonia #20036](https://github.com/AvaloniaUI/Avalonia/issues/20036) · [Avalonia #23348](https://github.com/AvaloniaUI/Avalonia/issues/23348) · [UniGetUI #5819](https://github.com/Devolutions/UniGetUI/issues/5819) · [StackOverflow #3287180](https://stackoverflow.com/questions/3287180/putting-ime-in-a-custom-text-box-derived-from-control) · [Vim #2800](https://github.com/vim/vim/issues/2800)
* **WinForms Input, Focus, Painting, Threading & DPI:** [`Control` Class](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control?view=windowsdesktop-11.0) · [`Control.PreProcessMessage`](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.control.preprocessmessage) · [`WM_GETDLGCODE`](https://learn.microsoft.com/en-us/windows/win32/dlgbox/wm-getdlgcode) · [`WM_SYSKEYDOWN`](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-syskeydown) · [`Virtual-Key Codes`](https://learn.microsoft.com/en-us/windows/win32/inputdev/virtual-key-codes) · [`TranslateMessage`](https://learn.microsoft.com/pl-pl/windows/win32/api/winuser/nf-winuser-translatemessage) · [MSDN Dirty Rectangles](https://learn.microsoft.com/en-us/archive/msdn-magazine/2006/september/%7B-end-bracket-%7D-dirty-rectangles) · [Microsoft Q&A #5886733](https://learn.microsoft.com/en-us/answers/questions/5886733/incorrect-dpi-scaling-in-winforms-custom-control-w) · [DevComm #931008](https://developercommunity.visualstudio.com/content/problem/931008/devicedpi-not-updated-based-on-current-screen.html) · [StackOverflow #1364116](https://stackoverflow.com/questions/1364116/avoiding-the-woes-of-invoke-begininvoke-in-cross-thread-winform-event-handling)
