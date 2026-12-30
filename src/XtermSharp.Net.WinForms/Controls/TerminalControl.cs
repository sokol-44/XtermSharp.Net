#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Fonts;
using XtermSharp.Net.Skia.Rendering;

namespace XtermSharp.Net.WinForms.Controls;

/// <summary>
/// Windows Forms terminal surface: renders engine cells directly through the
/// Skia renderer on a software <see cref="SKControl"/>.
/// </summary>
/// <remarks>
/// <para>
/// The control shares <see cref="TerminalBridge"/> with the Avalonia frontend so
/// engine locking, dirty-flag coalescing, search and clipboard handshakes behave
/// identically in both hosts.
/// </para>
/// <para>
/// Threading: every engine read happens under <see cref="TerminalBridge.AcquireLock"/>;
/// the paint holds that lock for the whole frame, which is the sanctioned
/// direct-under-lock option because the engine is not thread-safe.
/// </para>
/// </remarks>
public sealed class TerminalControl : SKControl
{
    private readonly TerminalBridge _bridge;
    /// <summary>
    /// engine ships the service but never instantiates it; host owns it
    /// </summary>
    private readonly SelectionService _selection;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly System.Windows.Forms.Timer _blinkTimer;
    private SkiaTerminalRenderer _renderer = null!;

    private double _fontSize = 14.0;
    private string _fontFamily = string.Empty;
    private bool _blinkOn = true;
    private int _lastDpi;
    private int _lastReportedCols;
    private int _lastReportedRows;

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
    /// Per-session palette cache. The engine bumps ColorVersion on any OSC color
    /// mutation; the renderer rebuilds only when the version moves (per-frame
    /// 256-entry conversion would waste the paint budget).
    /// </summary>
    private SKColor[]? _sessionPalette;
    private int _sessionPaletteVersion = -1;

    /// <summary>
    /// Effective color context for one frame - session palette (OSC 4) plus default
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
    }

    /// <summary>
    /// Creates the control with its own unattached bridge (designer/default
    /// construction). Attach a transport through <see cref="Bridge"/>.<see cref="TerminalBridge.Attach"/>
    /// before use.
    /// </summary>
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

        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        TabStop = true;

        // ~60 FPS invalidation timer; ticks are cheap when nothing is dirty.
        _frameTimer = new System.Windows.Forms.Timer { Interval = 16 };
        _frameTimer.Tick += OnFrameTick;

        // Cursor blink: 530 ms phase, standard xterm cadence.
        _blinkTimer = new System.Windows.Forms.Timer { Interval = 530 };
        _blinkTimer.Tick += OnBlinkTick;

        RebuildFont();
    }

    /// <summary>
    /// The engine/transport adapter behind this control. Hosts attach their
    /// transport here when the control was created without one and read terminal
    /// state through it.
    /// </summary>
    public TerminalBridge Bridge => _bridge;

    /// <summary>Terminal font size in DIPs; rebuilds metrics and repaints.</summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public double FontSize
    {
        get => _fontSize;
        set
        {
            if (Math.Abs(_fontSize - value) < 0.01) return;
            _fontSize = value;
            RebuildFont();
            UpdateMetricsAndResize();
            _bridge.MarkDirty();
            Invalidate();
        }
    }

    /// <summary>
    /// Selected font family. A legacy bundled name (or empty) resolves to the
    /// universal embedded face; any other name tries a system font and falls back
    /// to the universal face with OS fallback.
    /// </summary>
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public string FontFamily
    {
        get => _fontFamily;
        set
        {
            if (string.Equals(_fontFamily, value, StringComparison.Ordinal)) return;
            _fontFamily = value ?? string.Empty;
            RebuildFont();
            UpdateMetricsAndResize();
            _bridge.MarkDirty();
            Invalidate();
        }
    }

    /// <summary>
    /// Text form of the font chain link that actually won (<c>bundled:&lt;family&gt;</c>
    /// or <c>system:&lt;family&gt;</c>) plus the measured cell metrics. Hosts append this
    /// to their diagnostics log when a font problem is reported: the selected font
    /// name is not evidence of the rendered face.
    /// </summary>
    public string ResolvedFontDescription { get; private set; } = string.Empty;

    /// <summary>
    /// Loads the selected embedded typeface when available, then falls back to the
    /// system monospace chain. Cell metrics are recomputed in physical pixels for
    /// the current <see cref="Control.DeviceDpi"/>.
    /// </summary>
    private void RebuildFont()
    {
        var old = _renderer;
        var (configuration, source) = FontCatalog.ResolveConfiguration(_fontFamily, useOsFallback: false);
        var dpi = GetDeviceDpi();
        _lastDpi = dpi;
        var scale = dpi / 96f;
        _renderer = new SkiaTerminalRenderer(configuration, (float)(_fontSize * scale));
        old?.Dispose();

        ResolvedFontDescription =
            $"family={_renderer.PrimaryTypeface.FamilyName} source={source} size={_fontSize * scale:0.##} " +
            $"cell={_renderer.CellWidth:0.##}x{_renderer.CellHeight:0.##} baseline={_renderer.BaselineOffset:0.##}";
    }

    /// <summary>Current monitor DPI, defaulting to 96 when no handle/device value exists.</summary>
    private int GetDeviceDpi()
    {
        var dpi = DeviceDpi;
        return dpi > 0 ? dpi : 96;
    }

    /// <summary>
    /// Recomputes cell metrics for the current device DPI, derives cols/rows from
    /// the client size, and notifies the bridge (engine resize + transport SIGWINCH).
    /// Degenerate sizes smaller than one cell are ignored.
    /// </summary>
    private void UpdateMetricsAndResize()
    {
        if (IsInDesignMode() || !IsHandleCreated)
        {
            return;
        }

        var dpi = GetDeviceDpi();
        if (dpi != _lastDpi)
        {
            RebuildFont();
        }

        var cellWidth = _renderer.CellWidth;
        var cellHeight = _renderer.CellHeight;
        var width = ClientSize.Width;
        var height = ClientSize.Height;
        if (cellWidth <= 0 || cellHeight <= 0 || width < cellWidth || height < cellHeight)
        {
            return;
        }

        var cols = Math.Max(2, (int)Math.Floor(width / cellWidth));
        var rows = Math.Max(1, (int)Math.Floor(height / cellHeight));
        if (cols != _lastReportedCols || rows != _lastReportedRows)
        {
            _lastReportedCols = cols;
            _lastReportedRows = rows;
            _bridge.NotifyViewportResized(cols, rows, width, height);
        }

        Invalidate();
    }

    /// <summary>
    /// Re-reads the device DPI and re-syncs font metrics and the terminal viewport
    /// when the DPI changed. Hosts can call this after reparenting across monitors
    /// if the standard DPI notifications did not reach the control.
    /// </summary>
    public void RefreshDpiMetrics()
    {
        if (IsInDesignMode() || !IsHandleCreated)
        {
            return;
        }

        if (GetDeviceDpi() != _lastDpi)
        {
            RebuildFont();
        }

        UpdateMetricsAndResize();
    }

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

    /// <summary>Starts the frame timer when the control handle is created.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!IsInDesignMode())
        {
            _lastReportedCols = 0;
            _lastReportedRows = 0;
            UpdateMetricsAndResize();
            _frameTimer.Start();
            _blinkTimer.Start();
        }
    }

    /// <summary>Recomputes grid size when the control is resized.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateMetricsAndResize();
    }

    /// <summary>Rebuilds DPI-scaled font metrics and grid size after a monitor DPI change.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnDpiChangedAfterParent(EventArgs e)
    {
        base.OnDpiChangedAfterParent(e);
        RefreshDpiMetrics();
    }

    /// <summary>Stops the frame timer when the control handle is destroyed.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnHandleDestroyed(EventArgs e)
    {
        _frameTimer.Stop();
        _blinkTimer.Stop();
        base.OnHandleDestroyed(e);
    }

    /// <summary>Resets the cursor blink phase, updates IME position and reports focus-in.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        _blinkOn = true;
        SendFocusReport(focused: true);
        Invalidate();
    }

    /// <summary>Stops blinking in the visible phase and reports focus-out.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _blinkOn = true;
        SendFocusReport(focused: false);
        Invalidate();
    }

    /// <summary>
    /// 530 ms blink tick: toggles the cursor/blink phase only while the control has
    /// keyboard focus.
    /// </summary>
    /// <param name="sender">Timer.</param>
    /// <param name="e">Tick args.</param>
    private void OnBlinkTick(object? sender, EventArgs e)
    {
        if (!Focused)
        {
            return;
        }

        _blinkOn = !_blinkOn;
        _bridge.MarkDirty();
        Invalidate();
    }

    /// <summary>
    /// Sends DECSET 1004 focus-in/focus-out sequences when the remote program
    /// enabled focus reporting.
    /// </summary>
    /// <param name="focused">True on focus gain, false on focus loss.</param>
    private void SendFocusReport(bool focused)
    {
        bool sendFocus;
        lock (_bridge.AcquireLock())
        {
            sendFocus = _bridge.Terminal.SendFocus;
        }

        if (sendFocus)
        {
            _bridge.SendUserInput(focused ? "\x1b[I"u8 : "\x1b[O"u8);
        }
    }

    /// <summary>
    /// 16 ms tick: invalidate only when the bridge has pending changes, so an idle
    /// terminal performs no paints.
    /// </summary>
    /// <param name="sender">Timer.</param>
    /// <param name="e">Tick args.</param>
    private void OnFrameTick(object? sender, EventArgs e)
    {
        if (_bridge.ConsumeDirty())
        {
            Invalidate();
        }
    }

    /// <summary>Skips the GDI+ background erase: the Skia renderer clears the whole surface.</summary>
    /// <param name="pevent">Paint event args.</param>
    protected override void OnPaintBackground(PaintEventArgs pevent)
    {
    }

    /// <summary>
    /// Paints one frame: acquires the terminal lock, builds the render snapshot,
    /// and renders through the shared Skia renderer.
    /// </summary>
    /// <param name="e">Skia paint surface event args.</param>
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
            var terminal = _bridge.Terminal;
            var colors = GetColorContext(terminal);
            var selection = _selection;
            var selActive = selection.Active;
            var (selStart, selEnd) = OrderSelection(selection.Start, selection.End);
            var highlights = _bridge.GetSearchHighlights();
            var currentMatch = _bridge.CurrentSearchMatch;
            var currentMatchIndex = currentMatch is { } cm ? cm.Index - 1 : -1;

            var renderHighlights = new List<IReadOnlyList<(int Row, int StartCol, int EndCol)>>(highlights.Count);
            for (var i = 0; i < highlights.Count; i++)
            {
                var list = new List<(int Row, int StartCol, int EndCol)>(highlights[i].Count);
                foreach (var span in highlights[i])
                {
                    list.Add((span.Row, span.StartCol, span.EndCol));
                }
                renderHighlights.Add(list);
            }

            _renderer.Render(canvas, terminal, new TerminalRenderSnapshot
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
                BlinkOn = _blinkOn,
            });
        }

        canvas.Flush();
        base.OnPaintSurface(e);
    }

    /// <summary>Normalizes selection endpoints to start-before-end order.</summary>
    /// <param name="a">First endpoint.</param>
    /// <param name="b">Second endpoint.</param>
    /// <returns>Ordered start/end pair.</returns>
    private static (System.Drawing.Point Start, System.Drawing.Point End) OrderSelection(System.Drawing.Point a, System.Drawing.Point b)
    {
        if (a.Y < b.Y || (a.Y == b.Y && a.X <= b.X)) return (a, b);
        return (b, a);
    }

    /// <summary>True in the Visual Studio WinForms designer (own site or ancestor site).</summary>
    private bool IsInDesignMode() => DesignMode || IsAncestorSiteInDesignMode;

    /// <summary>Releases Skia renderer resources.</summary>
    /// <param name="disposing">True when called from user code.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _frameTimer.Stop();
            _frameTimer.Tick -= OnFrameTick;
            _frameTimer.Dispose();
            _blinkTimer.Stop();
            _blinkTimer.Tick -= OnBlinkTick;
            _blinkTimer.Dispose();
            _renderer?.Dispose();
        }
        base.Dispose(disposing);
    }
}
