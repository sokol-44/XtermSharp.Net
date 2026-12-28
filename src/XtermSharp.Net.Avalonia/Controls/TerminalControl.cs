#nullable enable
using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.Threading;
using SkiaSharp;
using XtermSharp.Net.Avalonia.Bridge;
using XtermSharp.Net.Avalonia.Fonts;
using XtermSharp.Net.Avalonia.Input;
using XtermSharp.Net.Skia.Fonts;
using XtermSharp.Net.Skia.Rendering;

namespace XtermSharp.Net.Avalonia.Controls;

/// <summary>
/// Skia terminal surface: renders engine cells directly through an
/// <see cref="ICustomDrawOperation"/> — no TextBlock/ItemsControl tree. A 16 ms
/// dispatcher timer repaints only when the bridge's dirty flag is set or the
/// cursor blink phase flips, so an idle terminal costs ~0 CPU.
/// </summary>
/// <remarks>
/// <para>
/// Threading: every engine read happens under <see cref="TerminalBridge.AcquireLock"/>;
/// the draw operation holds that lock for the whole frame (&lt; 2 ms for an 80x24
/// grid), which is the sanctioned direct-under-lock option because the engine is not
/// thread-safe.
/// </para>
/// <para>
/// MVVM seam: <see cref="SearchRequested"/> and <see cref="ZoomRequested"/> are plain
/// events because the control cannot reference a host view model. Clipboard
/// shortcuts are handled in-place; selection auto-copies on release (PuTTY behavior).
/// </para>
/// </remarks>
public sealed class TerminalControl : Control
{
    private readonly TerminalBridge _bridge;
    /// <summary>
    /// engine ships the service but never instantiates it; host owns it
    /// </summary>
    private readonly SelectionService _selection;
    private readonly DispatcherTimer _frameTimer;
    private SkiaTerminalRenderer _renderer = null!;

    private double _fontSize = 14.0;
    private string _fontFamily = string.Empty;
    private bool _blinkOn = true;
    private DateTime _lastBlinkFlip = DateTime.UtcNow;
    private bool _selecting;
    private int _lastReportedCols, _lastReportedRows;
    /// <summary>
    /// TextInput carries no modifiers in Avalonia 12
    /// </summary>
    private KeyModifiers _lastKeyModifiers;

    private float _cellWidth => _renderer.CellWidth;
    private float _cellHeight => _renderer.CellHeight;
    private float _baselineOffset => _renderer.BaselineOffset;

    /// <summary>
    /// Default terminal palette: black background, #BBBBBB display text.
    /// </summary>
    private static readonly SKColor DefaultBackground = new(0x00, 0x00, 0x00);
    private static readonly SKColor DefaultForeground = new(0xBB, 0xBB, 0xBB);
    private static readonly SKColor SelectionColor = new(0x26, 0x4F, 0x78);
    private static readonly SKColor CursorColor = new(0xAE, 0xAF, 0xAD);
    /// <summary>
    /// dim olive: all matches
    /// </summary>
    private static readonly SKColor SearchMatchColor = new(0x51, 0x5C, 0x2B);
    /// <summary>
    /// amber: current match
    /// </summary>
    private static readonly SKColor SearchCurrentColor = new(0xA8, 0x7F, 0x1F);

    /// <summary>
    /// Ctrl+Shift+F pressed — the hosting view toggles its search bar (the control
    /// cannot reference the app; the event is the MVVM seam).
    /// </summary>
    public event Action? SearchRequested;

    /// <summary>
    /// Zoom shortcut pressed. Delta +1/-1 steps the font size; 0 means "reset to the
    /// profile size". The hosting view routes this to its tab view model.
    /// </summary>
    public event Action<int>? ZoomRequested;

    /// <summary>
    /// Per-session palette cache. The engine bumps ColorVersion on any OSC color
    /// mutation; the renderer rebuilds only when the version moves (per-frame
    /// 256-entry conversion would waste the paint budget).
    /// </summary>
    private SKColor[]? _sessionPalette;
    private int _sessionPaletteVersion = -1;

    /// <summary>
    /// Effective color context for one frame — session palette (OSC 4) plus default
    /// fg/bg/cursor overrides (OSC 10/11/12). Built under the terminal lock; the
    /// control's theme constants are the fallbacks.
    /// </summary>
    private sealed class ColorContext
    {
        /// <summary>Session 256-color palette (SKColor form).</summary>
        public required SKColor[] Palette { get; init; }

        /// <summary>Effective default foreground (override or theme).</summary>
        public required SKColor Foreground { get; init; }

        /// <summary>Effective default background (override or theme).</summary>
        public required SKColor Background { get; init; }

        /// <summary>Effective cursor color (override or theme).</summary>
        public required SKColor Cursor { get; init; }

        /// <summary>Maps an SGR color index (0-255, 256=default, 257=inverted-default) to SKColor.</summary>
        /// <param name="index">Packed palette index.</param>
        /// <param name="isForeground">Whether the cell attribute uses it as foreground.</param>
        /// <returns>Resolved Skia color.</returns>
        public SKColor Resolve(int index, bool isForeground)
            => index switch
            {
                Renderer.DefaultColor => isForeground ? Foreground : Background,
                Renderer.InvertedDefaultColor => isForeground ? Background : Foreground,
                >= 0 and < 256 => Palette[index],
                _ => isForeground ? Foreground : Background
            };
    }

    /// <summary>
    /// Creates the control with its own unattached bridge, which is what XAML and
    /// templates require (a parameterless constructor). Attach a transport through
    /// <see cref="Bridge"/>.<see cref="TerminalBridge.Attach"/> before use.
    /// </summary>
    /// <remarks>
    /// The control does not dispose the bridge: hosts that attached a transport own
    /// the bridge lifetime (typically one bridge per tab, disposed with the tab).
    /// </remarks>
    public TerminalControl()
        : this(new TerminalBridge())
    {
    }

    /// <summary>
    /// Creates the control bound to a host-owned bridge (the host wires engine and
    /// transport, and disposes the bridge with the tab).
    /// </summary>
    /// <param name="bridge">Engine + transport adapter; the control never owns the transport.</param>
    public TerminalControl(TerminalBridge bridge)
    {
        _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
        _selection = new SelectionService(bridge.Terminal);
        Focusable = true;
        ClipToBounds = true;

        // ~60 FPS invalidation timer; ticks are cheap when nothing is dirty.
        _frameTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Render, OnFrameTick);

        FontCatalog.RegisterBundledFonts();
        RebuildFont();
        // The timer polls the bridge's dirty flag; no StateChanged subscription is
        // needed (an empty lambda would only leak the bridge → control reference).
    }

    /// <summary>
    /// The engine/transport adapter behind this control. Hosts attach their
    /// transport here when the control was created without one (XAML/template use)
    /// and read terminal state through it.
    /// </summary>
    public TerminalBridge Bridge => _bridge;

    /// <summary>Terminal font size in DIPs; rebuilds metrics and re-measures the grid.</summary>
    public double FontSize
    {
        get => _fontSize;
        set
        {
            if (Math.Abs(_fontSize - value) < 0.01) return;
            _fontSize = value;
            RebuildFont();
            InvalidateMeasure();
            InvalidateArrange();
            _bridge.MarkDirty();
        }
    }

    /// <summary>
    /// Selected font family. A name registered in <see cref="FontCatalog"/> resolves
    /// to that bundled face; an unregistered name or a stream that fails to parse
    /// falls back to the system monospace chain (last resort only).
    /// </summary>
    public string FontFamily
    {
        get => _fontFamily;
        set
        {
            if (string.Equals(_fontFamily, value, StringComparison.Ordinal)) return;
            _fontFamily = value ?? string.Empty;
            RebuildFont();
            InvalidateMeasure();
            InvalidateArrange();
            _bridge.MarkDirty();
        }
    }

    /// <summary>
    /// Text form of the font chain link that actually won (<c>bundled:&lt;family&gt;</c>
    /// or <c>system:&lt;family&gt;</c>) plus the measured cell metrics. Hosts append this
    /// to their diagnostics log when a font problem is reported: the selected combo
    /// entry is not evidence of the rendered face.
    /// </summary>
    public string ResolvedFontDescription { get; private set; } = string.Empty;

    /// <summary>
    /// Builds the frame's color context; caller MUST hold the terminal lock.
    /// Palette conversion is cached by <see cref="Terminal.ColorVersion"/>.
    /// </summary>
    /// <param name="terminal">Engine under lock.</param>
    /// <returns>Per-frame palette plus default/override colors.</returns>
    private ColorContext GetColorContext(Terminal terminal)
    {
        if (_sessionPaletteVersion != terminal.ColorVersion || _sessionPalette is null)
        {
            var palette = new SKColor[256];
            for (var i = 0; i < 256; i++)
            {
                var c = terminal.Palette[i];
                palette[i] = new SKColor(c.Red, c.Green, c.Blue);
            }

            _sessionPalette = palette;
            _sessionPaletteVersion = terminal.ColorVersion;
        }

        return new ColorContext
        {
            Palette = _sessionPalette,
            Foreground = ToSk(terminal.ForegroundOverride) ?? DefaultForeground,
            Background = ToSk(terminal.BackgroundOverride) ?? DefaultBackground,
            Cursor = ToSk(terminal.CursorOverride) ?? CursorColor
        };
    }

    /// <summary>Engine <see cref="XtermSharp.Net.Color"/> → SKColor (null override passes through).</summary>
    /// <param name="c">Engine color or null.</param>
    /// <returns>Skia color or null.</returns>
    private static SKColor? ToSk(XtermSharp.Net.Color? c)
        => c is { } v ? new SKColor(v.Red, v.Green, v.Blue) : null;

    /// <summary>Starts/stops the frame timer with visual-tree attachment.</summary>
    /// <param name="e">Attachment event args.</param>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // Reset so a real arrange after (re)attach always re-reports the viewport,
        // and force layout so the first non-degenerate arrange happens promptly.
        _lastReportedCols = 0;
        _lastReportedRows = 0;
        InvalidateMeasure();
        InvalidateArrange();
        _frameTimer.Start();
    }

    /// <summary>Stops the frame timer when the control leaves the visual tree.</summary>
    /// <param name="e">Detachment event args.</param>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _frameTimer.Stop();
        // Drop reported size so reattach/rebind re-syncs even when bounds are unchanged.
        _lastReportedCols = 0;
        _lastReportedRows = 0;
        base.OnDetachedFromVisualTree(e);
    }

    /// <summary>16 ms tick: repaint only when dirty or the blink phase changed.</summary>
    /// <param name="sender">Timer.</param>
    /// <param name="e">Tick args.</param>
    private void OnFrameTick(object? sender, EventArgs e)
    {
        var dirty = _bridge.ConsumeDirty();

        // Cursor blink: 530 ms phase, standard xterm cadence.
        if ((DateTime.UtcNow - _lastBlinkFlip).TotalMilliseconds >= 530)
        {
            _blinkOn = !_blinkOn;
            _lastBlinkFlip = DateTime.UtcNow;
            dirty = true;
        }

        if (dirty)
        {
            InvalidateVisual();
        }
    }

    /// <summary>
    /// Loads the selected bundled typeface when available, then falls back to the
    /// system monospace chain (Cascadia Mono → Consolas → DejaVu Sans Mono →
    /// Liberation Mono). Cell metrics are recomputed in logical pixels and reported
    /// through <see cref="ResolvedFontDescription"/>.
    /// </summary>
    private void RebuildFont()
    {
        var old = _renderer;
        var (configuration, source) = FontCatalog.ResolveConfiguration(_fontFamily, useOsFallback: false);
        _renderer = new SkiaTerminalRenderer(configuration, (float)_fontSize);
        old?.Dispose();

        ResolvedFontDescription =
            $"family={_renderer.PrimaryTypeface.FamilyName} source={source} size={_fontSize:0.##} " +
            $"cell={_renderer.CellWidth:0.##}x{_renderer.CellHeight:0.##} baseline={_renderer.BaselineOffset:0.##}";
    }

    /// <summary>Grid geometry from the arranged pixel size.</summary>
    /// <param name="finalSize">Arranged size.</param>
    /// <returns>Unmodified size.</returns>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var result = base.ArrangeOverride(finalSize);

        // Ignore degenerate pre-layout/hidden passes (0x0 / collapsing splitter/tab).
        // Reporting them would resize the engine to 2x1 and can emit a bogus PTY size.
        if (_cellWidth <= 0 || _cellHeight <= 0 ||
            finalSize.Width < _cellWidth || finalSize.Height < _cellHeight)
        {
            return result;
        }

        var cols = Math.Max(2, (int)Math.Floor(finalSize.Width / _cellWidth));
        var rows = Math.Max(1, (int)Math.Floor(finalSize.Height / _cellHeight));

        if (cols != _lastReportedCols || rows != _lastReportedRows)
        {
            _lastReportedCols = cols;
            _lastReportedRows = rows;
            // Notify engine + remote SIGWINCH (bridge skips no-op resizes).
            _bridge.NotifyViewportResized(cols, rows, (int)finalSize.Width, (int)finalSize.Height);
        }

        return result;
    }

    /// <summary>Desired size: the engine's current grid in pixels.</summary>
    /// <param name="availableSize">Available size (ignored: the grid drives layout).</param>
    /// <returns>Grid size in DIPs.</returns>
    protected override Size MeasureOverride(Size availableSize)
    {
        // Do not return the 80x24 default grid as desired size: that biases parent
        // layout toward 80x24 before the first real arrange. The terminal fills the
        // space the parent gives it; report a tiny minimum (not 80x24).
        return new Size(_cellWidth * 2, _cellHeight);
    }

    /// <summary>Hands rendering to the custom Skia draw operation.</summary>
    /// <param name="context">Drawing context supplied by Avalonia.</param>
    public override void Render(DrawingContext context)
    {
        context.Custom(new TerminalDrawOperation(this, new Rect(0, 0, Bounds.Width, Bounds.Height)));
    }

    // ---- Input ----

    /// <summary>Key press → VT bytes via <see cref="KeyMapper"/>; app shortcuts intercepted first.</summary>
    /// <param name="e">Key event.</param>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        _lastKeyModifiers = e.KeyModifiers;

        // Ctrl+Shift+C / Ctrl+Shift+V: clipboard, not terminal input.
        // Ctrl+Shift+F: search bar toggle — the host view owns the bar.
        if (e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift))
        {
            if (e.Key == Key.C) { _ = CopySelectionAsync(); e.Handled = true; return; }
            if (e.Key == Key.V) { _ = PasteAsync(); e.Handled = true; return; }
            if (e.Key == Key.F) { SearchRequested?.Invoke(); e.Handled = true; return; }
        }

        // Font zoom: Ctrl+= / Ctrl+- step, Ctrl+0 resets to the profile size.
        // OemPlus/OemMinus are the unshifted keys; Add/Subtract cover the numpad.
        if (e.KeyModifiers == KeyModifiers.Control)
        {
            if (e.Key is Key.OemPlus or Key.Add) { ZoomRequested?.Invoke(+1); e.Handled = true; return; }
            if (e.Key is Key.OemMinus or Key.Subtract) { ZoomRequested?.Invoke(-1); e.Handled = true; return; }
            if (e.Key is Key.D0 or Key.NumPad0) { ZoomRequested?.Invoke(0); e.Handled = true; return; }
        }

        bool appCursor, appKeypad;
        lock (_bridge.AcquireLock())
        {
            appCursor = _bridge.Terminal.ApplicationCursor;
            appKeypad = _bridge.Terminal.ApplicationKeypad;
        }

        var bytes = KeyMapper.MapKey(e, appCursor, appKeypad);
        if (bytes is not null)
        {
            _bridge.SendUserInput(bytes);
            e.Handled = true;
        }
    }

    /// <summary>Composed printable text (IME/dead keys) → UTF-8.</summary>
    /// <param name="e">Text input event.</param>
    protected override void OnTextInput(TextInputEventArgs e)
    {
        base.OnTextInput(e);
        // TextInputEventArgs has no modifiers in Avalonia 12; use the last key-down
        // modifiers (Ctrl-composed text is suppressed by MapKey handling already).
        var bytes = KeyMapper.MapTextInput(e.Text, _lastKeyModifiers);
        if (bytes is not null)
        {
            _bridge.SendUserInput(bytes);
            e.Handled = true;
        }
    }

    /// <summary>
    /// Copies the engine selection to the system clipboard (Avalonia 12 DataTransfer
    /// API). Public for a host's context menu.
    /// </summary>
    /// <returns>Completion task.</returns>
    public async Task CopySelectionAsync()
    {
        string text;
        lock (_bridge.AcquireLock())
        {
            text = _selection.GetSelectedText();
        }

        if (text.Length > 0 && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            var transfer = new DataTransfer();
            transfer.Add(DataTransferItem.CreateText(text));
            // Ownership passes to the clipboard; do not dispose (API contract).
            await clipboard.SetDataAsync(transfer).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Pastes clipboard text, honoring bracketed paste mode. Public for a host's
    /// context menu.
    /// </summary>
    /// <returns>Completion task.</returns>
    public async Task PasteAsync()
    {
        if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard)
        {
            return;
        }

        string? text;
        using (var transfer = await clipboard.TryGetDataAsync().ConfigureAwait(true))
        {
            // Returned transfer must be disposed by the caller (API contract).
            text = transfer is null ? null : await transfer.TryGetTextAsync().ConfigureAwait(true);
        }

        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        bool bracketed;
        lock (_bridge.AcquireLock())
        {
            bracketed = _bridge.Terminal.BracketedPasteMode;
        }

        // Normalize CRLF→CR: shells expect Enter, not embedded LFs (PuTTY behavior).
        var payload = System.Text.Encoding.UTF8.GetBytes(text.Replace("\r\n", "\r").Replace("\n", "\r"));
        if (bracketed)
        {
            var wrapped = new byte[payload.Length + 12];
            "\x1b[200~"u8.CopyTo(wrapped);
            payload.CopyTo(wrapped.AsSpan(6));
            "\x1b[201~"u8.CopyTo(wrapped.AsSpan(6 + payload.Length));
            _bridge.SendUserInput(wrapped);
        }
        else
        {
            _bridge.SendUserInput(payload);
        }
    }

    /// <summary>Converts a pointer position to (col, row) cell coordinates.</summary>
    /// <param name="p">Position relative to the control.</param>
    /// <returns>0-based column and row.</returns>
    private (int Col, int Row) PointToCell(Point p)
        => ((int)Math.Clamp(p.X / _cellWidth, 0, int.MaxValue),
            (int)Math.Clamp(p.Y / _cellHeight, 0, int.MaxValue));

    /// <summary>Wheel: mouse reporting when active, else scrollback ±3 lines.</summary>
    /// <param name="e">Wheel event.</param>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var (col, row) = PointToCell(e.GetPosition(this));
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (terminal.MouseMode != MouseMode.Off)
            {
                // Wheel up = button 4, down = 5 (engine EncodeMouseButton contract).
                var flags = terminal.EncodeMouseButton(e.Delta.Y > 0 ? 4 : 5, false,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                    e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                    e.KeyModifiers.HasFlag(KeyModifiers.Control));
                terminal.SendEvent(flags, col, row);
            }
            else
            {
                terminal.ScrollLines(e.Delta.Y > 0 ? -3 : 3);
                _bridge.MarkDirty();
            }
        }

        e.Handled = true;
    }

    /// <summary>Press: start selection or forward mouse-down to the remote program.</summary>
    /// <param name="e">Pointer event.</param>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        var props = e.GetCurrentPoint(this).Properties;
        var (col, row) = PointToCell(e.GetPosition(this));

        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (terminal.MouseMode != MouseMode.Off && !e.KeyModifiers.HasFlag(KeyModifiers.Shift))
            {
                // Shift bypasses reporting (xterm convention) for local selection.
                if (terminal.MouseMode.SendButtonPress() || terminal.MouseMode == MouseMode.X10)
                {
                    var button = props.IsLeftButtonPressed ? 0 : props.IsMiddleButtonPressed ? 1 : 2;
                    var flags = terminal.EncodeMouseButton(button, false,
                        false, e.KeyModifiers.HasFlag(KeyModifiers.Alt), e.KeyModifiers.HasFlag(KeyModifiers.Control));
                    terminal.SendEvent(flags, col, row);
                }
            }
            else if (props.IsLeftButtonPressed)
            {
                if (e.ClickCount == 2)
                {
                    _selection.SelectWordOrExpression(col, row);
                }
                else if (e.ClickCount == 3)
                {
                    _selection.SelectRow(row);
                }
                else
                {
                    _selection.StartSelection(row, col);
                    _selecting = true;
                    e.Pointer.Capture(this);
                }

                _bridge.MarkDirty();
            }
            else if (props.IsRightButtonPressed)
            {
                // PuTTY convention: right-click with a selection pastes it; without
                // one, leave the event unhandled so the host's context menu opens.
                if (_selection.Active && _selection.GetSelectedText().Length > 0)
                {
                    _ = PasteAsync();
                    e.Handled = true;
                }

                return;
            }
        }

        e.Handled = true;
    }

    /// <summary>Drag: extend the selection or forward motion events.</summary>
    /// <param name="e">Pointer event.</param>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var (col, row) = PointToCell(e.GetPosition(this));
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (_selecting)
            {
                _selection.DragExtend(row, col);
                _bridge.MarkDirty();
            }
            else if (terminal.MouseMode.SendButtonTracking() || terminal.MouseMode.SendMotionEvent())
            {
                var props = e.GetCurrentPoint(this).Properties;
                var button = props.IsLeftButtonPressed ? 0 : props.IsMiddleButtonPressed ? 1 : props.IsRightButtonPressed ? 2 : 3;
                terminal.SendMouseMotion(terminal.EncodeMouseButton(button, false,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                    e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                    e.KeyModifiers.HasFlag(KeyModifiers.Control)), col, row);
            }
        }
    }

    /// <summary>Release: finish the selection (auto-copy) or forward mouse-up.</summary>
    /// <param name="e">Pointer event.</param>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var (col, row) = PointToCell(e.GetPosition(this));
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (_selecting)
            {
                _selecting = false;
                e.Pointer.Capture(null);
                _selection.DragExtend(row, col);
                _bridge.MarkDirty();

                // PuTTY behavior: selecting copies immediately.
                if (_selection.GetSelectedText().Length > 0)
                {
                    _ = CopySelectionAsync();
                }
            }
            else if (terminal.MouseMode != MouseMode.Off && terminal.MouseMode.SendButtonRelease()
                     && e.InitialPressMouseButton != MouseButton.Right)
            {
                var button = e.InitialPressMouseButton switch
                {
                    MouseButton.Left => 0,
                    MouseButton.Middle => 1,
                    _ => 2
                };
                var flags = terminal.EncodeMouseButton(button, true,
                    e.KeyModifiers.HasFlag(KeyModifiers.Shift),
                    e.KeyModifiers.HasFlag(KeyModifiers.Alt),
                    e.KeyModifiers.HasFlag(KeyModifiers.Control));
                terminal.SendEvent(flags, col, row);
            }
        }

        e.Handled = true;
    }

    /// <summary>Releases Skia resources when the control dies.</summary>
    /// <param name="e">Unloaded event args.</param>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        _frameTimer.Stop();
        _renderer?.Dispose();
    }

    /// <summary>
    /// Custom Skia draw operation. Runs on the render thread and takes the terminal
    /// lock for the whole paint (frame budget &lt; 2 ms for an 80x24 grid, so
    /// direct-under-lock is the sanctioned option).
    /// </summary>
    private sealed class TerminalDrawOperation : ICustomDrawOperation
    {
        private readonly TerminalControl _owner;

        public TerminalDrawOperation(TerminalControl owner, Rect bounds)
        {
            _owner = owner;
            Bounds = bounds;
        }

        public Rect Bounds { get; }
        public bool HitTest(Point p) => Bounds.Contains(p);
        public bool Equals(ICustomDrawOperation? other) => false;
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature leaseFeature)
            {
                return;
            }

            using var lease = leaseFeature.Lease();
            var canvas = lease.SkCanvas;
            var o = _owner;

            lock (o._bridge.AcquireLock())
            {
                var terminal = o._bridge.Terminal;
                var colors = o.GetColorContext(terminal);
                var selection = o._selection;
                var selActive = selection.Active;
                var (selStart, selEnd) = OrderSelection(selection.Start, selection.End);
                var highlights = o._bridge.GetSearchHighlights();
                var currentMatch = o._bridge.CurrentSearchMatch;
                var currentMatchIndex = currentMatch is { } cm ? cm.Index - 1 : -1;

                var renderHighlights = new System.Collections.Generic.List<System.Collections.Generic.IReadOnlyList<(int Row, int StartCol, int EndCol)>>(highlights.Count);
                for (var i = 0; i < highlights.Count; i++)
                {
                    var list = new System.Collections.Generic.List<(int Row, int StartCol, int EndCol)>(highlights[i].Count);
                    foreach (var span in highlights[i])
                    {
                        list.Add((span.Row, span.StartCol, span.EndCol));
                    }
                    renderHighlights.Add(list);
                }

                o._renderer.Render(canvas, terminal, new TerminalRenderSnapshot
                {
                    Colors = new TerminalColorContext
                    {
                        Palette = colors.Palette,
                        Foreground = colors.Foreground,
                        Background = colors.Background,
                        Cursor = colors.Cursor,
                        Selection = SelectionColor,
                    },
                    SelectionActive = selActive,
                    SelectionStart = (selStart.Y, selStart.X),
                    SelectionEnd = (selEnd.Y, selEnd.X),
                    SearchHighlights = renderHighlights,
                    CurrentSearchMatchIndex = currentMatchIndex,
                    SearchMatchColor = SearchMatchColor,
                    SearchCurrentColor = SearchCurrentColor,
                    BlinkOn = o._blinkOn,
                });
            }
        }

        private static (System.Drawing.Point Start, System.Drawing.Point End) OrderSelection(System.Drawing.Point a, System.Drawing.Point b)
        {
            if (a.Y < b.Y || (a.Y == b.Y && a.X <= b.X)) return (a, b);
            return (b, a);
        }
    }
}
