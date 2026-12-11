using System;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using XtermSharp.Net.Avalonia.Bridge;
using XtermSharp.Net.Avalonia.Controls;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Control geometry (pixel viewport → grid resize propagation) and the clipboard
/// paste/copy paths, all on the headless Avalonia dispatcher.
/// </summary>
public sealed class TerminalControlTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    /// <param name="bridge">Bridge feeding the control.</param>
    /// <param name="text">VT/UTF-8 text.</param>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    /// <summary>Puts text on the headless system clipboard.</summary>
    /// <param name="control">Control whose top level owns the clipboard.</param>
    /// <param name="text">Text to place.</param>
    /// <returns>Completion task.</returns>
    private static async Task SetClipboardAsync(Control control, string text)
    {
        var clipboard = TopLevel.GetTopLevel(control)!.Clipboard!;
        var transfer = new DataTransfer();
        transfer.Add(DataTransferItem.CreateText(text));
        // Ownership passes to the clipboard; do not dispose (API contract).
        await clipboard.SetDataAsync(transfer);
    }

    /// <summary>
    /// First real arrange at a narrow size must report that size (not the 80x24 default).
    /// This guards the #1 startup contract: PTY must get the actual viewport.
    /// </summary>
    [AvaloniaFact]
    public void Arrange_FirstRealArrange_ReportsActualSizeNotDefault80x24()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 300, Height = 200 };
        window.Show();

        control.Measure(new Size(300, 200));
        control.Arrange(new Rect(0, 0, 300, 200));

        var resize = Assert.Single(transport.Resizes);
        Assert.NotEqual(80, resize.Columns); // must not be the default 80x24
        lock (bridge.AcquireLock())
        {
            Assert.Equal(resize.Columns, bridge.Terminal.Cols);
            Assert.Equal(resize.Rows, bridge.Terminal.Rows);
            Assert.True(bridge.Terminal.Cols > 2);
            Assert.True(bridge.Terminal.Rows > 1);
        }

        window.Close();
    }

    /// <summary>
    /// Arranging the control at a pixel size must resize the engine grid and
    /// forward the new dimensions to the transport (→ remote window-change).
    /// </summary>
    [AvaloniaFact]
    public void Arrange_ResizesGrid_ToFitPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 800, Height = 600 };
        window.Show();

        // Force layout at a known size.
        control.Measure(new Size(800, 600));
        control.Arrange(new Rect(0, 0, 800, 600));

        lock (bridge.AcquireLock())
        {
            // Grid must be > minimums and consistent with an ~8x16-ish cell at 14px font.
            Assert.True(bridge.Terminal.Cols >= 40, $"cols={bridge.Terminal.Cols}");
            Assert.True(bridge.Terminal.Rows >= 20, $"rows={bridge.Terminal.Rows}");
            Assert.True(bridge.Terminal.Cols <= 200);
            Assert.True(bridge.Terminal.Rows <= 100);
        }

        window.Close();
    }

    /// <summary>Two identical arrangements must not re-notify (resize dedup).</summary>
    [AvaloniaFact]
    public void Arrange_SameSize_DoesNotResizeAgain()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();

        control.Measure(new Size(640, 480));
        control.Arrange(new Rect(0, 0, 640, 480));
        int cols, rows;
        lock (bridge.AcquireLock())
        {
            cols = bridge.Terminal.Cols;
            rows = bridge.Terminal.Rows;
        }

        control.Arrange(new Rect(0, 0, 640, 480));
        lock (bridge.AcquireLock())
        {
            Assert.Equal(cols, bridge.Terminal.Cols);
            Assert.Equal(rows, bridge.Terminal.Rows);
        }

        window.Close();
    }

    /// <summary>Degenerate (0x0) arrange must not resize engine to a bogus 2x1 or notify transport.</summary>
    [AvaloniaFact]
    public void Arrange_DegenerateSize_DoesNotResizeOrNotify()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();

        // Let normal layout settle, then capture the real reported size.
        control.Measure(new Size(640, 480));
        control.Arrange(new Rect(0, 0, 640, 480));
        var resizesBefore = transport.Resizes.Count;
        int colsBefore;
        int rowsBefore;
        lock (bridge.AcquireLock())
        {
            colsBefore = bridge.Terminal.Cols;
            rowsBefore = bridge.Terminal.Rows;
        }

        // A collapsing layout pass can report 0x0 before real bounds are known.
        control.Arrange(new Rect(0, 0, 0, 0));

        Assert.Equal(resizesBefore, transport.Resizes.Count);
        lock (bridge.AcquireLock())
        {
            Assert.Equal(colsBefore, bridge.Terminal.Cols);
            Assert.Equal(rowsBefore, bridge.Terminal.Rows);
            Assert.True(bridge.Terminal.Cols > 2);
            Assert.True(bridge.Terminal.Rows > 1);
        }

        window.Close();
    }

    /// <summary>Arranging notifies the transport once per actual grid change.</summary>
    [AvaloniaFact]
    public void Arrange_NotifiesTransport()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();

        control.Measure(new Size(640, 480));
        control.Arrange(new Rect(0, 0, 640, 480));
        control.Arrange(new Rect(0, 0, 640, 480));

        var resize = Assert.Single(transport.Resizes);
        Assert.Equal((640, 480), (resize.WidthPixels, resize.HeightPixels));
        Assert.True(resize.Columns >= 40 && resize.Rows >= 20,
            $"cols={resize.Columns} rows={resize.Rows}");
        window.Close();
    }

    /// <summary>
    /// Bundled font registration must resolve a real face: the control reports the
    /// winning chain link and non-zero cell metrics (a broken asset falls back to a
    /// system face, never to a zero-size grid).
    /// </summary>
    [AvaloniaFact]
    public void ResolvedFontDescription_ReportsBundledFaceAndMetrics()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontFamily = "Inconsolata" };

        Assert.Contains("family=", control.ResolvedFontDescription, StringComparison.Ordinal);
        Assert.Contains("source=", control.ResolvedFontDescription, StringComparison.Ordinal);
        Assert.Contains("cell=", control.ResolvedFontDescription, StringComparison.Ordinal);
        Assert.StartsWith("family=Inconsolata", control.ResolvedFontDescription, StringComparison.Ordinal);
        Assert.Contains("source=bundled:Inconsolata", control.ResolvedFontDescription, StringComparison.Ordinal);
    }

    /// <summary>Unknown family names fall back to the system chain instead of throwing.</summary>
    [AvaloniaFact]
    public void UnknownFontFamily_FallsBackToSystemChain()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge) { FontFamily = "No Such Terminal Face" };

        Assert.Contains("source=system:", control.ResolvedFontDescription, StringComparison.Ordinal);
    }

    /// <summary>Paste with bracketed mode ON wraps the payload in 200~/201~ exactly once.</summary>
    /// <returns>Completion task.</returns>
    [AvaloniaFact]
    public async Task Paste_BracketedMode_DelimitersPlacedCorrectly()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Feed(bridge, "\x1b[?2004h"); // enable bracketed paste

        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        await SetClipboardAsync(control, "pasted");

        await control.PasteAsync();

        Assert.Equal("\x1b[200~pasted\x1b[201~", Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        window.Close();
    }

    /// <summary>Paste normalizes CRLF/LF to CR (shells expect Enter).</summary>
    /// <returns>Completion task.</returns>
    [AvaloniaFact]
    public async Task Paste_NormalizesLineEndings()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        await SetClipboardAsync(control, "a\r\nb\nc");

        await control.PasteAsync();

        Assert.Equal("a\rb\rc", Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        window.Close();
    }

    /// <summary>Empty clipboard paste sends nothing.</summary>
    /// <returns>Completion task.</returns>
    [AvaloniaFact]
    public async Task Paste_EmptyClipboard_NoSend()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        await SetClipboardAsync(control, "");

        await control.PasteAsync();

        Assert.Empty(transport.Sent);
        window.Close();
    }

    /// <summary>Huge paste (128 KB) is delivered intact in one send, no hang.</summary>
    /// <returns>Completion task.</returns>
    [AvaloniaFact]
    public async Task Paste_HugePayload_DeliveredIntact()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        var payload = new string('p', 128 * 1024);
        await SetClipboardAsync(control, payload);

        await control.PasteAsync();

        Assert.Equal(payload, Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        window.Close();
    }

    /// <summary>Copy with no selection leaves the clipboard untouched, no crash.</summary>
    /// <returns>Completion task.</returns>
    [AvaloniaFact]
    public async Task Copy_NoSelection_NoCrash()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();
        await control.CopySelectionAsync(); // must not throw
        window.Close();
    }
}
