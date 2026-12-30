#nullable enable
using System;
using System.Buffers;
using System.Collections.Generic;
using System.ComponentModel;
using System.Text;
using System.Windows.Forms;
using SkiaSharp;
using SkiaSharp.Views.Desktop;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.Skia.Rendering;
using XtermSharp.Net.WinForms.Fonts;
using XtermSharp.Net.WinForms.Input;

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
    private readonly WinFormsImeHandler _ime;
    private readonly System.Windows.Forms.Timer _frameTimer;
    private readonly System.Windows.Forms.Timer _blinkTimer;
    private SkiaTerminalRenderer _renderer = null!;

    private double _fontSize = 14.0;
    private string _fontFamily = string.Empty;
    private bool _blinkOn = true;
    private int _lastDpi;
    private int _lastReportedCols;
    private int _lastReportedRows;
    private char? _pendingHighSurrogate;
    private bool _suppressNextSysChar;
    private bool _selecting;
    private bool _mouseReportActive;
    private int _mouseReportButton = 3;
    private int _mouseButton = 3;

    private const int WmGetDlgCode = 0x0087;
    private const int DlgcWantArrows = 0x0001;
    private const int DlgcWantTab = 0x0002;
    private const int DlgcWantAllKeys = 0x0004;
    private const int DlgcWantChars = 0x0080;

    private const int WmKeyDown = 0x0100;
    private const int WmKeyUp = 0x0101;
    private const int WmChar = 0x0102;
    private const int WmDeadChar = 0x0103;
    private const int WmSysKeyDown = 0x0104;
    private const int WmSysKeyUp = 0x0105;
    private const int WmSysChar = 0x0106;
    private const int WmSysDeadChar = 0x0107;
    private const int VkProcessKey = 0xE5;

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
        _ime = new WinFormsImeHandler(this, CommitImeText, GetCursorClientPixelPos);

        // IME must be enabled on the custom control for IMM32 messages to flow.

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

    /// <summary>Enables IME input for the custom terminal control.</summary>
    protected override ImeMode DefaultImeMode => ImeMode.On;

    /// <summary>Allows WinForms to attach the IME context to the control.</summary>
    protected override bool CanEnableIme => true;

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

        _ime.UpdateCompositionPosition();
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
        _ime.UpdateCompositionPosition();
        SendFocusReport(focused: true);
        Invalidate();
    }

    /// <summary>Stops blinking in the visible phase and reports focus-out.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnLostFocus(EventArgs e)
    {
        base.OnLostFocus(e);
        _blinkOn = true;
        _pendingHighSurrogate = null;
        _suppressNextSysChar = false;
        SendFocusReport(focused: false);
        Invalidate();
    }

    /// <summary>
    /// Accepts navigation/control keys and Ctrl/Alt combinations as terminal input
    /// so WinForms does not consume them as dialog or mnemonic navigation.
    /// </summary>
    /// <param name="keyData">Key plus modifier flags.</param>
    /// <returns><c>true</c> when the key should reach the control's key handling.</returns>
    protected override bool IsInputKey(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        if (key is Keys.Up or Keys.Down or Keys.Left or Keys.Right
            or Keys.Tab or Keys.Enter or Keys.Escape
            or Keys.Home or Keys.End or Keys.PageUp or Keys.PageDown
            or Keys.Insert or Keys.Delete or Keys.Back
            or (>= Keys.F1 and <= Keys.F12))
        {
            return true;
        }

        if ((keyData & (Keys.Control | Keys.Alt)) != 0)
        {
            return true;
        }

        return base.IsInputKey(keyData);
    }

    /// <summary>Treats all characters as terminal input (never dialog mnemonics).</summary>
    /// <param name="charCode">The character to test.</param>
    /// <returns>Always <c>true</c>.</returns>
    protected override bool IsInputChar(char charCode) => true;

    /// <summary>
    /// Intercepts keys that would otherwise be consumed before <see cref="WndProc"/>:
    /// F10 and Alt Meta combinations. Never intercepts while the IME owns the key.
    /// </summary>
    /// <param name="msg">The Win32 message.</param>
    /// <param name="keyData">Key plus modifiers.</param>
    /// <returns><c>true</c> when the key was sent to the terminal.</returns>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (msg.Msg is WmKeyDown or WmSysKeyDown &&
            unchecked((int)msg.WParam & 0xFFFF) == VkProcessKey)
        {
            return false;
        }

        // Clipboard and selection shortcuts, not terminal input.
        if (keyData == (Keys.Control | Keys.Shift | Keys.C) || keyData == (Keys.Control | Keys.Insert))
        {
            CopySelection();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.V) || keyData == (Keys.Shift | Keys.Insert))
        {
            Paste();
            return true;
        }

        if (keyData == (Keys.Control | Keys.Shift | Keys.A))
        {
            SelectAll();
            return true;
        }

        if (keyData == Keys.F10 || WinFormsKeyMapper.IsMetaCandidate(keyData))
        {
            if (SendMappedKey(keyData))
            {
                if (msg.Msg == WmSysKeyDown)
                {
                    _suppressNextSysChar = true;
                }
                return true;
            }
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>
    /// Handles dialog-code negotiation, mapped key-down sequences, dead-key
    /// swallowing, character input and Alt syschar suppression.
    /// </summary>
    /// <param name="m">Win32 message.</param>
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WmGetDlgCode)
        {
            m.Result = (nint)(DlgcWantArrows | DlgcWantTab | DlgcWantAllKeys | DlgcWantChars);
            return;
        }

        if (_ime.TryProcessMessage(ref m))
        {
            return;
        }

        switch (m.Msg)
        {
            case WmKeyDown:
            case WmSysKeyDown:
                var vk = unchecked((int)m.WParam & 0xFFFF);
                if (vk == VkProcessKey)
                {
                    return; // The IME owns this keystroke.
                }

                if (SendMappedKey((Keys)vk | ModifierKeys))
                {
                    if (m.Msg == WmSysKeyDown)
                    {
                        _suppressNextSysChar = true;
                    }
                    return;
                }
                break;

            case WmSysKeyUp:
                _suppressNextSysChar = false;
                break;

            case WmKeyUp:
                break;

            case WmDeadChar:
            case WmSysDeadChar:
                return; // Wait for TranslateMessage to deliver the composed WM_CHAR.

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

    /// <summary>
    /// Maps a key-down to VT bytes using DECCKM/DECKPAM/LNM state and sends them.
    /// </summary>
    /// <param name="keyData">Key plus modifiers.</param>
    /// <returns><c>true</c> when a sequence was mapped and sent.</returns>
    private bool SendMappedKey(Keys keyData)
    {
        bool applicationCursorKeys;
        bool applicationKeypad;
        bool newLineMode;
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            applicationCursorKeys = terminal.ApplicationCursor;
            applicationKeypad = terminal.ApplicationKeypad;
            newLineMode = terminal.NewLineMode;
        }

        var bytes = WinFormsKeyMapper.MapKey(keyData, applicationCursorKeys, applicationKeypad, newLineMode);
        if (bytes is null)
        {
            return false;
        }

        _bridge.SendUserInput(bytes);
        return true;
    }

    /// <summary>
    /// Handles a UTF-16 <c>WM_CHAR</c> code unit: combines surrogate pairs, drops
    /// control characters already sent by the key mapper, and sends UTF-8.
    /// </summary>
    /// <param name="ch">UTF-16 code unit.</param>
    private void HandleWmChar(char ch)
    {
        if (char.IsHighSurrogate(ch))
        {
            _pendingHighSurrogate = ch;
            return;
        }

        string text;
        if (char.IsLowSurrogate(ch))
        {
            if (_pendingHighSurrogate is not char high)
            {
                return; // Drop an unpaired low surrogate.
            }

            _pendingHighSurrogate = null;
            text = new string([high, ch]);
        }
        else
        {
            _pendingHighSurrogate = null;
            if (ch < 0x20 || ch == 0x7F)
            {
                return; // Control chars were already emitted by the key mapper.
            }
            text = ch.ToString();
        }

        SendUtf8(text);
    }

    /// <summary>IME commits are always text input; reset any pending surrogate latch and send UTF-8.</summary>
    /// <param name="text">Committed IME text.</param>
    private void CommitImeText(string text)
    {
        _pendingHighSurrogate = null;
        SendUtf8(text);
        _ime.UpdateCompositionPosition();
    }

    /// <summary>Returns the terminal cursor cell origin in client physical pixels.</summary>
    private (int X, int Y) GetCursorClientPixelPos()
    {
        lock (_bridge.AcquireLock())
        {
            var buffer = _bridge.Terminal.Buffer;
            return ((int)(buffer.CursorX * _renderer.CellWidth),
                (int)(buffer.CursorY * _renderer.CellHeight));
        }
    }

    /// <summary>Encodes text as UTF-8 and sends it to the transport.</summary>
    /// <param name="text">Text to send.</param>
    private void SendUtf8(string text)
    {
        var maxBytes = Encoding.UTF8.GetMaxByteCount(text.Length);
        var rented = ArrayPool<byte>.Shared.Rent(maxBytes);
        try
        {
            var written = Encoding.UTF8.GetBytes(text.AsSpan(), rented);
            _bridge.SendUserInput(rented.AsSpan(0, written));
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }
    }

    /// <summary>Converts a client pixel position to a zero-based cell coordinate.</summary>
    /// <param name="p">Position relative to the control's client area.</param>
    /// <returns>Column and row.</returns>
    private (int Col, int Row) PointToCell(System.Drawing.Point p)
    {
        var cellWidth = _renderer.CellWidth;
        var cellHeight = _renderer.CellHeight;
        if (cellWidth <= 0 || cellHeight <= 0)
        {
            return (0, 0);
        }

        return (Math.Max(0, (int)(p.X / cellWidth)), Math.Max(0, (int)(p.Y / cellHeight)));
    }

    /// <summary>
    /// Wheel: forwards button 4/5 when the remote program enabled mouse reporting,
    /// otherwise scrolls scrollback by three lines per notch.
    /// </summary>
    /// <param name="e">Mouse event args.</param>
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        var (col, row) = PointToCell(e.Location);
        var shift = (ModifierKeys & Keys.Shift) != 0;
        var alt = (ModifierKeys & Keys.Alt) != 0;
        var ctrl = (ModifierKeys & Keys.Control) != 0;
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (terminal.MouseMode != MouseMode.Off)
            {
                // Wheel up = button 4, down = 5 (engine EncodeMouseButton contract).
                var flags = terminal.EncodeMouseButton(e.Delta > 0 ? 4 : 5, false, shift, alt, ctrl);
                terminal.SendEvent(flags, col, row);
            }
            else
            {
                terminal.ScrollLines(e.Delta > 0 ? -3 : 3);
                _bridge.MarkDirty();
            }
        }

        if (e is HandledMouseEventArgs handled)
        {
            handled.Handled = true;
        }
    }

    /// <summary>
    /// Press: focuses the control and starts a selection or forwards mouse-down to
    /// the remote program when button reporting is active (Shift bypasses
    /// reporting for local selection, xterm convention).
    /// </summary>
    /// <param name="e">Mouse event args.</param>
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        var (col, row) = PointToCell(e.Location);
        var shift = (ModifierKeys & Keys.Shift) != 0;
        var alt = (ModifierKeys & Keys.Alt) != 0;
        var ctrl = (ModifierKeys & Keys.Control) != 0;
        var changed = false;
        var pasteSelection = false;
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (terminal.MouseMode != MouseMode.Off && !shift)
            {
                var button = MouseButtonIndex(e.Button);
                if (button >= 0)
                {
                    _mouseButton = button;
                    if (terminal.MouseMode.SendButtonPress() || terminal.MouseMode == MouseMode.X10)
                    {
                        var flags = terminal.EncodeMouseButton(button, false, false, alt, ctrl);
                        terminal.SendEvent(flags, col, row);
                        _mouseReportActive = true;
                        _mouseReportButton = button;
                    }
                }
            }
            else if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks == 2)
                {
                    _selection.SelectWordOrExpression(col, row);
                }
                else if (e.Clicks == 3)
                {
                    _selection.SelectRow(row);
                }
                else
                {
                    _selection.StartSelection(row, col);
                    _selecting = true;
                    Capture = true;
                }

                _mouseButton = 0;
                _bridge.MarkDirty();
                changed = true;
            }
            else if (e.Button == MouseButtons.Right)
            {
                // PuTTY convention: right-click with a selection pastes it; without
                // one the event passes through so the host's context menu opens.
                pasteSelection = _selection.Active && _selection.GetSelectedText().Length > 0;
            }
        }

        if (changed)
        {
            Invalidate();
        }

        if (pasteSelection)
        {
            Paste();
        }
    }

    /// <summary>
    /// Drag: extends the local selection or forwards button-motion events to the
    /// remote program.
    /// </summary>
    /// <param name="e">Mouse event args.</param>
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        var (col, row) = PointToCell(e.Location);
        var shift = (ModifierKeys & Keys.Shift) != 0;
        var alt = (ModifierKeys & Keys.Alt) != 0;
        var ctrl = (ModifierKeys & Keys.Control) != 0;
        var changed = false;
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (_selecting)
            {
                _selection.DragExtend(row, col);
                _bridge.MarkDirty();
                changed = true;
            }
            else if (terminal.MouseMode == MouseMode.AnyEvent ||
                     (terminal.MouseMode == MouseMode.ButtonEventTracking && _mouseButton < 3))
            {
                var flags = terminal.EncodeMouseButton(_mouseButton, false, shift, alt, ctrl);
                terminal.SendMouseMotion(flags, col, row);
            }
        }

        if (changed)
        {
            Invalidate();
        }
    }

    /// <summary>Release: finishes the selection or forwards mouse-up to the remote program.</summary>
    /// <param name="e">Mouse event args.</param>
    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        var (col, row) = PointToCell(e.Location);
        var shift = (ModifierKeys & Keys.Shift) != 0;
        var alt = (ModifierKeys & Keys.Alt) != 0;
        var ctrl = (ModifierKeys & Keys.Control) != 0;
        var changed = false;
        string? autoCopyText = null;
        lock (_bridge.AcquireLock())
        {
            var terminal = _bridge.Terminal;
            if (_selecting && e.Button == MouseButtons.Left)
            {
                _selecting = false;
                Capture = false;
                _selection.DragExtend(row, col);
                _bridge.MarkDirty();
                changed = true;

                // PuTTY behavior: selecting copies immediately.
                var selected = _selection.GetSelectedText();
                if (selected.Length > 0)
                {
                    autoCopyText = selected;
                }
            }

            if (_mouseReportActive && MouseButtonIndex(e.Button) == _mouseReportButton)
            {
                _mouseReportActive = false;
                var button = _mouseReportButton;
                _mouseReportButton = 3;
                _mouseButton = 3;
                if (terminal.MouseMode != MouseMode.Off && terminal.MouseMode.SendButtonRelease())
                {
                    var flags = terminal.EncodeMouseButton(button, true, shift, alt, ctrl);
                    terminal.SendEvent(flags, col, row);
                }
            }
            else if (e.Button == MouseButtons.Left)
            {
                _mouseButton = 3;
            }
        }

        if (changed)
        {
            Invalidate();
        }

        if (autoCopyText is not null)
        {
            SetClipboardText(autoCopyText);
        }
    }

    /// <summary>Clears a pending selection drag if mouse capture is lost.</summary>
    /// <param name="e">Event args.</param>
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _selecting)
        {
            _selecting = false;
            _mouseButton = 3;
            _bridge.MarkDirty();
        }
    }

    private static int MouseButtonIndex(MouseButtons button) => button switch
    {
        MouseButtons.Left => 0,
        MouseButtons.Middle => 1,
        MouseButtons.Right => 2,
        _ => -1
    };

    /// <summary>
    /// Copies the engine selection to the system clipboard. Public for a host's
    /// context menu; call on the UI thread.
    /// </summary>
    public void CopySelection()
    {
        string text;
        lock (_bridge.AcquireLock())
        {
            text = _selection.GetSelectedText();
        }

        if (text.Length > 0)
        {
            SetClipboardText(text);
        }
    }

    /// <summary>
    /// Pastes system clipboard text, honoring bracketed paste mode and normalizing
    /// line endings to CR. Public for a host's context menu; call on the UI thread.
    /// </summary>
    public void Paste()
    {
        string? raw;
        try
        {
            raw = Clipboard.ContainsText() ? Clipboard.GetText(TextDataFormat.UnicodeText) : null;
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return;
        }

        if (string.IsNullOrEmpty(raw))
        {
            return;
        }

        // Strip an embedded bracketed-paste terminator so pasted data cannot close
        // the mode early, then normalize CRLF/LF to CR (shells expect Enter).
        var normalized = raw
            .Replace("\x1b[201~", string.Empty, StringComparison.Ordinal)
            .Replace("\r\n", "\r", StringComparison.Ordinal)
            .Replace('\n', '\r');

        bool bracketed;
        lock (_bridge.AcquireLock())
        {
            bracketed = _bridge.Terminal.BracketedPasteMode;
        }

        SendUtf8(bracketed ? $"\x1b[200~{normalized}\x1b[201~" : normalized);
    }

    /// <summary>
    /// Selects the visible buffer contents through the selection service.
    /// Public for a host's context menu; call on the UI thread.
    /// </summary>
    public void SelectAll()
    {
        lock (_bridge.AcquireLock())
        {
            _selection.SelectAll();
            _bridge.MarkDirty();
        }

        Invalidate();
    }

    /// <summary>Places text on the system clipboard, ignoring transient clipboard locks.</summary>
    /// <param name="text">Text to copy.</param>
    private static void SetClipboardText(string text)
    {
        try
        {
            Clipboard.SetDataObject(text, copy: true, retryTimes: 5, retryDelay: 20);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            // Clipboard busy or unavailable: copy is best-effort (same as paste).
        }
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

        RenderFrame(e.Surface.Canvas);
        base.OnPaintSurface(e);
    }

    /// <summary>
    /// Renders one frame into a fresh bitmap through the same snapshot/palette/renderer
    /// path used by <see cref="OnPaintSurface"/>. Internal test seam for glyph tests.
    /// </summary>
    /// <param name="width">Bitmap width in pixels.</param>
    /// <param name="height">Bitmap height in pixels.</param>
    /// <returns>Rendered frame; caller disposes.</returns>
    internal SKBitmap RenderFrameToBitmap(int width, int height)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        RenderFrame(canvas);
        return bitmap;
    }

    /// <summary>Current renderer cell metrics in pixels. Internal test seam.</summary>
    internal (float Width, float Height) CellMetrics => (_renderer.CellWidth, _renderer.CellHeight);

    /// <summary>Builds the render snapshot under the terminal lock and paints one frame.</summary>
    /// <param name="canvas">Target canvas.</param>
    private void RenderFrame(SKCanvas canvas)
    {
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
