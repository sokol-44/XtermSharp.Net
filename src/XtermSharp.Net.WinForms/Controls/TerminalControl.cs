#nullable enable
using System;
using System.Windows.Forms;
using SkiaSharp.Views.Desktop;
using XtermSharp.Net.Bridge;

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
/// The control does not dispose the bridge: hosts that attached a transport own the
/// bridge lifetime (typically one bridge per tab, disposed with the tab).
/// </para>
/// </remarks>
public sealed class TerminalControl : SKControl
{
    private readonly TerminalBridge _bridge;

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

        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw |
            ControlStyles.Selectable,
            true);
        TabStop = true;
    }

    /// <summary>
    /// The engine/transport adapter behind this control. Hosts attach their
    /// transport here when the control was created without one and read terminal
    /// state through it.
    /// </summary>
    public TerminalBridge Bridge => _bridge;
}
