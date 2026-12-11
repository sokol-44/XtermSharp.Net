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
    private readonly SelectionService _selection; // engine ships the service but never instantiates it; host owns it
    private readonly DispatcherTimer _frameTimer;
    private readonly SKPaint _textPaint = new() { IsAntialias = true };
    private readonly SKPaint _fillPaint = new() { IsAntialias = false };
    private SKFont _font = null!;
    private SKTypeface _typeface = null!;
    private bool _ownsTypeface; // cached catalog typefaces are shared; never dispose them here

    private float _cellWidth = 8f;
    private float _cellHeight = 16f;
    private float _baselineOffset = 12f;
    private double _fontSize = 14.0;
    private string _fontFamily = string.Empty;
    private bool _blinkOn = true;
    private DateTime _lastBlinkFlip = DateTime.UtcNow;
    private bool _selecting;
    private int _lastReportedCols, _lastReportedRows;
    private KeyModifiers _lastKeyModifiers; // TextInput carries no modifiers in Avalonia 12

    // Default terminal palette: black background, #BBBBBB display text.
    private static readonly SKColor DefaultBackground = new(0x00, 0x00, 0x00);
    private static readonly SKColor DefaultForeground = new(0xBB, 0xBB, 0xBB);
    private static readonly SKColor SelectionColor = new(0x26, 0x4F, 0x78);
    private static readonly SKColor CursorColor = new(0xAE, 0xAF, 0xAD);
    private static readonly SKColor SearchMatchColor = new(0x51, 0x5C, 0x2B);       // dim olive: all matches
    private static readonly SKColor SearchCurrentColor = new(0xA8, 0x7F, 0x1F);     // amber: current match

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

    // Per-session palette cache. The engine bumps ColorVersion on any OSC color
    // mutation; the renderer rebuilds only when the version moves (per-frame
    // 256-entry conversion would waste the paint budget).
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
        if (_ownsTypeface)
        {
            _typeface?.Dispose();
        }
        _font?.Dispose();

        var bundled = FontCatalog.Resolve(_fontFamily);
        // A registered face can still be empty/corrupt; validate before using it
        // so a broken asset falls through to the system chain instead of tofu.
        if (bundled is not null && !UsableTypeface(bundled))
        {
            bundled = null;
        }

        _ownsTypeface = bundled is null;

        // Report which link of the chain won — identical glyph failures were seen
        // with several faces, so the actual host font must be recorded rather than
        // inferred from the selected combo entry.
        (SKTypeface typeface, string source) resolved = bundled is not null
            ? (bundled, $"bundled:{_fontFamily}")
            : ResolveSystemFont();
        _typeface = resolved.typeface;
        _font = new SKFont(_typeface, (float)_fontSize) { LinearMetrics = true };

        _font.GetFontMetrics(out var m);
        _cellWidth = MathF.Ceiling(_font.MeasureText("M"));
        _cellHeight = MathF.Ceiling(m.Descent - m.Ascent + m.Leading);
        _baselineOffset = MathF.Ceiling(-m.Ascent);

        ResolvedFontDescription =
            $"family={_typeface.FamilyName} source={resolved.source} size={_fontSize:0.##} " +
            $"cell={_cellWidth:0.##}x{_cellHeight:0.##} baseline={_baselineOffset:0.##}";
    }

    /// <summary>
    /// Walks the system monospace fallback chain and reports the winning link.
    /// <see cref="SKTypeface.Default"/> is the last resort when no named family resolves.
    /// </summary>
    /// <returns>Resolved typeface and its diagnostic label.</returns>
    private static (SKTypeface Typeface, string Source) ResolveSystemFont()
    {
        string[] chain = ["Cascadia Mono", "Consolas", "DejaVu Sans Mono", "Liberation Mono"];
        foreach (var family in chain)
        {
            var candidate = SKTypeface.FromFamilyName(family);
            if (UsableTypeface(candidate))
            {
                return (candidate!, $"system:{family}");
            }

            // Skia may return a fallback face for a missing family; reject it
            // explicitly instead of rendering an unrelated face under its name.
        }

        return (SKTypeface.Default, "system:default");
    }

    /// <summary>
    /// Rejects empty/broken faces and faces without ASCII coverage before they reach
    /// the renderer (the bundled-asset fallback path must be trusted).
    /// </summary>
    /// <param name="typeface">Candidate face.</param>
    /// <returns><c>true</c> when the face can render this control's text.</returns>
    private static bool UsableTypeface(SKTypeface? typeface)
        => typeface is not null
           && !string.IsNullOrWhiteSpace(typeface.FamilyName)
           && typeface.GlyphCount > 0
           && typeface.ContainsGlyphs("AM");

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
        _font.Dispose();
        // Bundled typefaces are owned by FontCatalog's cache and shared across tabs.
        if (_ownsTypeface)
        {
            _typeface.Dispose();
        }
        _textPaint.Dispose();
        _fillPaint.Dispose();
    }

    /// <summary>
    /// Custom Skia draw operation. Runs on the render thread and takes the terminal
    /// lock for the whole paint (frame budget &lt; 2 ms for an 80x24 grid, so
    /// direct-under-lock is the sanctioned option).
    /// </summary>
    private sealed class TerminalDrawOperation : ICustomDrawOperation
    {
        private readonly TerminalControl _owner;

        /// <summary>Creates the operation for one frame.</summary>
        /// <param name="owner">Control whose engine/fonts/paints are sampled.</param>
        /// <param name="bounds">Dirty rectangle.</param>
        public TerminalDrawOperation(TerminalControl owner, Rect bounds)
        {
            _owner = owner;
            Bounds = bounds;
        }

        /// <inheritdoc/>
        public Rect Bounds { get; }

        /// <inheritdoc/>
        /// <param name="p">Point in control coordinates.</param>
        /// <returns><c>true</c> when the point is inside this frame.</returns>
        public bool HitTest(Point p) => Bounds.Contains(p);

        /// <inheritdoc/>
        /// <param name="other">Other operation.</param>
        /// <returns>Always <c>false</c>: every frame re-renders.</returns>
        public bool Equals(ICustomDrawOperation? other) => false;

        /// <inheritdoc/>
        public void Dispose() { }

        /// <summary>Three-pass paint: backgrounds → glyph runs → cursor.</summary>
        /// <param name="context">Immediate (Skia) drawing context.</param>
        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature(typeof(ISkiaSharpApiLeaseFeature)) is not ISkiaSharpApiLeaseFeature leaseFeature)
            {
                return; // non-Skia backend: nothing to draw
            }

            using var lease = leaseFeature.Lease();
            var canvas = lease.SkCanvas;
            var o = _owner;

            lock (o._bridge.AcquireLock())
            {
                var terminal = o._bridge.Terminal;
                var buffer = (Buffer)terminal.Buffer;
                var cols = terminal.Cols;
                var rows = terminal.Rows;
                var cw = o._cellWidth;
                var ch = o._cellHeight;

                // Session palette + fg/bg/cursor overrides (OSC 4/10/11/12).
                var colors = o.GetColorContext(terminal);
                canvas.Clear(colors.Background);

                var selection = o._selection;
                var selActive = selection.Active;
                var (selStart, selEnd) = OrderSelection(selection.Start, selection.End);

                // Search highlights per visible row (buffer coords). Snapshot taken
                // under the same lock; stale searches return empty (no mis-draw).
                var highlights = o._bridge.GetSearchHighlights();
                var currentMatch = o._bridge.CurrentSearchMatch;
                var currentMatchIndex = currentMatch is { } cm ? cm.Index - 1 : -1;

                for (var row = 0; row < rows; row++)
                {
                    var lineIndex = buffer.YDisp + row;
                    if (lineIndex < 0 || lineIndex >= buffer.Lines.Length)
                    {
                        continue; // viewport beyond buffer content: cleared background stays
                    }

                    var line = buffer.Lines[lineIndex];
                    if (line is null)
                    {
                        continue;
                    }

                    var y = row * ch;
                    var lineLen = line.Length;

                    // Pass 1: batched background runs.
                    var runStart = 0;
                    var runColor = CellBackground(lineLen > 0 ? line[0] : default, selActive, lineIndex, 0, selStart, selEnd, colors);
                    for (var col = 1; col <= cols; col++)
                    {
                        var color = col < cols
                            ? CellBackground(col < lineLen ? line[col] : default, selActive, lineIndex, col, selStart, selEnd, colors)
                            : (SKColor?)null;
                        if (color != runColor || col == cols)
                        {
                            if (runColor is { } bg && bg != colors.Background)
                            {
                                o._fillPaint.Color = bg;
                                canvas.DrawRect(runStart * cw, y, (col - runStart) * cw, ch, o._fillPaint);
                            }

                            runStart = col;
                            runColor = color;
                        }
                    }

                    // Pass 1.5: search-match highlight overlays. Semi-transparent so
                    // SGR backgrounds/selection stay visible beneath; the current
                    // match uses the stronger amber tint.
                    for (var mi = 0; mi < highlights.Count; mi++)
                    {
                        foreach (var (hRow, hStart, hEnd) in highlights[mi])
                        {
                            if (hRow != lineIndex)
                            {
                                continue;
                            }

                            o._fillPaint.Color = (mi == currentMatchIndex ? SearchCurrentColor : SearchMatchColor).WithAlpha(140);
                            canvas.DrawRect(hStart * cw, y, (hEnd - hStart) * cw, ch, o._fillPaint);
                        }
                    }

                    // Pass 2: glyph runs grouped by attribute. Runs are flushed at
                    // attribute changes AND wide-char boundaries so every glyph lands
                    // on its exact cell x (font advances ≠ integer cell widths).
                    var textStart = 0;
                    var sb = new System.Text.StringBuilder();
                    var runAttr = lineLen > 0 ? line[0].Attribute : 0;
                    for (var col = 0; col <= cols; col++)
                    {
                        var cell = col < cols && col < lineLen ? line[col] : default;
                        var attr = col < cols ? cell.Attribute : -1;

                        // Spacer cell after a wide glyph (Width==0): contributes nothing.
                        var isSpacer = col < cols && cell.Width == 0;
                        // A wide glyph must start its own run: it occupies 2 cells and
                        // the following cell is a spacer, never part of the same string.
                        var isWide = col < cols && cell.Width == 2;

                        if (attr != runAttr || isWide || col == cols)
                        {
                            if (sb.Length > 0)
                            {
                                DrawGlyphRun(canvas, o, sb.ToString(), textStart, y, runAttr, colors);
                                sb.Clear();
                            }

                            textStart = col;
                            runAttr = attr;
                        }

                        if (col < cols && !isSpacer)
                        {
                            // Code==0 means blank cell; render as space to keep run alignment.
                            // Code is the authoritative code point (NStack's Rune.ToString()
                            // pads ASCII with NULs, which painted tofu boxes).
                            sb.Append(cell.Code == 0 ? ' ' : char.ConvertFromUtf32(cell.Code));

                            if (isWide)
                            {
                                // Flush the wide glyph alone; next iteration starts after its spacer.
                                DrawGlyphRun(canvas, o, sb.ToString(), textStart, y, runAttr, colors);
                                sb.Clear();
                                textStart = col + 2;
                            }
                        }
                    }
                }

                // Pass 3: cursor (block/underline/bar per DECSCUSR, blink honored).
                DrawCursor(canvas, o, terminal, buffer, cols, rows, colors);
            }
        }

        /// <summary>
        /// Draws one attribute-homogeneous glyph run starting at cell
        /// <paramref name="startCol"/>. Each character is positioned at its exact cell
        /// x (font advance widths drift from the integer cell grid over long runs).
        /// Handles INVERSE fg/bg swap, DIM, BLINK and decorations.
        /// </summary>
        /// <param name="canvas">Target canvas.</param>
        /// <param name="o">Owning control (font, paints, blink phase, metrics).</param>
        /// <param name="text">Run text.</param>
        /// <param name="startCol">First cell column of the run.</param>
        /// <param name="y">Run top edge in pixels.</param>
        /// <param name="attribute">Packed SGR attribute.</param>
        /// <param name="colors">Frame color context.</param>
        private static void DrawGlyphRun(SKCanvas canvas, TerminalControl o, string text, int startCol, float y, int attribute, ColorContext colors)
        {
            var flags = (FLAGS)(attribute >> 18);
            if (flags.HasFlag(FLAGS.INVISIBLE))
            {
                return; // hidden text: skip glyphs entirely
            }

            if (flags.HasFlag(FLAGS.BLINK) && !o._blinkOn)
            {
                return; // blink-off phase shares the cursor's 530 ms clock
            }

            var fgIndex = (attribute >> 9) & 0x1FF;
            var bgIndex = attribute & 0x1FF;
            var fg = flags.HasFlag(FLAGS.INVERSE)
                ? colors.Resolve(bgIndex, isForeground: false) // inverse: paint the background color as text
                : colors.Resolve(fgIndex, isForeground: true);
            if (flags.HasFlag(FLAGS.DIM))
            {
                fg = fg.WithAlpha(160);
            }

            o._textPaint.Color = fg;
            o._textPaint.IsStroke = false;
            o._font.Embolden = flags.HasFlag(FLAGS.BOLD);
            o._font.SkewX = flags.HasFlag(FLAGS.ITALIC) ? -0.2f : 0f;

            var baselineY = y + o._baselineOffset;
            var cell = 0;
            foreach (var rune in text.EnumerateRunes())
            {
                var cells = Math.Max(1, RuneHelper.ConsoleWidth((uint)rune.Value));
                var x = (startCol + cell) * o._cellWidth;
                var glyph = rune.ToString();

                // Blank cells are alignment padding — no glyph, no decorations.
                if (glyph != " ")
                {
                    // Underline/strikethrough decorate a run AFTER its glyphs and
                    // leave SKPaint in stroke mode. Reset immediately before every
                    // DrawText so a later run can never rasterize outlined tofu.
                    o._textPaint.IsStroke = false;
                    o._textPaint.StrokeWidth = 0;
                    o._textPaint.PathEffect = null;
                    canvas.DrawText(glyph, x, baselineY, o._font, o._textPaint);
                }

                cell += cells;
            }

            var runX = startCol * o._cellWidth;
            var runWidth = cell * o._cellWidth;
            if (flags.HasFlag(FLAGS.UNDERLINE))
            {
                o._textPaint.IsStroke = true;
                o._textPaint.StrokeWidth = 1;
                canvas.DrawLine(runX, baselineY + 2, runX + runWidth, baselineY + 2, o._textPaint);
            }

            if (flags.HasFlag(FLAGS.CrossedOut))
            {
                o._textPaint.IsStroke = true;
                o._textPaint.StrokeWidth = 1;
                canvas.DrawLine(runX, y + o._cellHeight / 2, runX + runWidth, y + o._cellHeight / 2, o._textPaint);
            }

            // Leave the shared paint in fill mode for the next frame's decorations
            // and cursor; glyph drawing resets it again regardless.
            o._textPaint.IsStroke = false;
            o._textPaint.StrokeWidth = 0;
            o._textPaint.PathEffect = null;
        }

        /// <summary>Paints the cursor if visible, in-viewport, and blink-on.</summary>
        /// <param name="canvas">Target canvas.</param>
        /// <param name="o">Owning control (focus paints, metrics).</param>
        /// <param name="terminal">Engine state (cursor visibility/style).</param>
        /// <param name="buffer">Buffer holding cursor coordinates.</param>
        /// <param name="cols">Grid columns.</param>
        /// <param name="rows">Grid rows.</param>
        /// <param name="colors">Frame color context.</param>
        private static void DrawCursor(SKCanvas canvas, TerminalControl o, Terminal terminal, Buffer buffer, int cols, int rows, ColorContext colors)
        {
            if (terminal.CursorHidden)
            {
                return;
            }

            var cursorRow = buffer.Y + buffer.YBase - buffer.YDisp;
            if (cursorRow < 0 || cursorRow >= rows)
            {
                return; // scrolled out of view
            }

            var style = terminal.CursorStyle;
            var blinking = style is CursorStyle.BlinkBlock or CursorStyle.BlinkUnderline or CursorStyle.BlinkingBar;
            if (blinking && !o._blinkOn)
            {
                return;
            }

            var x = Math.Min(buffer.X, cols - 1) * o._cellWidth;
            var y = cursorRow * o._cellHeight;
            o._fillPaint.Color = colors.Cursor.WithAlpha(180);

            switch (style)
            {
                case CursorStyle.BlinkUnderline or CursorStyle.SteadyUnderline:
                    canvas.DrawRect(x, y + o._cellHeight - 2, o._cellWidth, 2, o._fillPaint);
                    break;
                case CursorStyle.BlinkingBar or CursorStyle.SteadyBar:
                    canvas.DrawRect(x, y, 2, o._cellHeight, o._fillPaint);
                    break;
                default: // block
                    canvas.DrawRect(x, y, o._cellWidth, o._cellHeight, o._fillPaint);
                    break;
            }
        }

        /// <summary>Cell background: inverse video and selection override the SGR background.</summary>
        /// <param name="cell">Cell to inspect.</param>
        /// <param name="selActive">Whether a selection exists.</param>
        /// <param name="lineIndex">Buffer line index of the cell.</param>
        /// <param name="col">Cell column.</param>
        /// <param name="selStart">Selection start (buffer coords).</param>
        /// <param name="selEnd">Selection end (buffer coords).</param>
        /// <param name="colors">Frame color context.</param>
        /// <returns>Background color, or null for "keep the default background".</returns>
        private static SKColor? CellBackground(CharData cell, bool selActive, int lineIndex, int col,
            System.Drawing.Point selStart, System.Drawing.Point selEnd, ColorContext colors)
        {
            if (selActive && InSelection(lineIndex, col, selStart, selEnd))
            {
                return SelectionColor;
            }

            var flags = (FLAGS)(cell.Attribute >> 18);
            var bg = cell.Attribute & 0x1FF;
            var fg = (cell.Attribute >> 9) & 0x1FF;
            if (flags.HasFlag(FLAGS.INVERSE))
            {
                return colors.Resolve(fg, isForeground: true);
            }

            return bg == Renderer.DefaultColor ? null : colors.Resolve(bg, isForeground: false);
        }

        /// <summary>Orders selection endpoints (the engine stores drag order, not sorted order).</summary>
        /// <param name="a">First endpoint.</param>
        /// <param name="b">Second endpoint.</param>
        /// <returns>Start and end in buffer order.</returns>
        private static (System.Drawing.Point Start, System.Drawing.Point End) OrderSelection(System.Drawing.Point a, System.Drawing.Point b)
            => (a.Y < b.Y || (a.Y == b.Y && a.X <= b.X)) ? (a, b) : (b, a);

        /// <summary>Linear selection containment test in buffer coordinates.</summary>
        /// <param name="row">Cell row.</param>
        /// <param name="col">Cell column.</param>
        /// <param name="start">Selection start.</param>
        /// <param name="end">Selection end.</param>
        /// <returns><c>true</c> when the cell is selected.</returns>
        private static bool InSelection(int row, int col, System.Drawing.Point start, System.Drawing.Point end)
        {
            if (row < start.Y || row > end.Y) return false;
            if (row == start.Y && col < start.X) return false;
            if (row == end.Y && col > end.X) return false;
            return true;
        }
    }
}
