using System;
using System.Drawing;
using System.Windows.Forms;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Demo;

/// <summary>
/// Sample window: a fill-docked terminal control over the in-process echo
/// transport. A real host replaces <see cref="DemoEchoTransport"/> with an
/// adapter over its SSH channel or PTY.
/// </summary>
public sealed class MainForm : Form
{
    private readonly DemoEchoTransport _transport = new();
    private readonly TerminalControl _terminal;

    /// <summary>Creates the sample form and wires the echo transport.</summary>
    public MainForm()
    {
        Text = "XtermSharp.Net.WinForms Demo";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1000, 600);

        _terminal = new TerminalControl { Dock = DockStyle.Fill };
        Controls.Add(_terminal);

        // Defensive fallback for host reparenting paths that skip child DPI
        // notifications; the control deduplicates by cached DPI.
        DpiChanged += (_, _) => _terminal.RefreshDpiMetrics();
        Shown += (_, _) => _terminal.Focus();
        FormClosed += (_, _) =>
        {
            _transport.Stop();
            _transport.Dispose();
        };

        _terminal.Bridge.Attach(_transport);
        _transport.Start();
    }
}
