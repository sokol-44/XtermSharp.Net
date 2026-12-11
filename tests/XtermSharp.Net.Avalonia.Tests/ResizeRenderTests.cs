using System;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using SkiaSharp;
using XtermSharp.Net.Avalonia.Bridge;
using XtermSharp.Net.Avalonia.Controls;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Render-side regression tests for 0.2.2: 256-color SGR must reach pixels and
/// a width shrink/reflow must not leave stale glyph remnants.
/// </summary>
public sealed class ResizeRenderTests
{
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    private static SKBitmap Capture(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.InvalidateVisual();
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new System.IO.MemoryStream();
        frame!.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static SKBitmap CaptureUntil(Window window, Func<SKBitmap, bool> ok)
    {
        SKBitmap? last = null;
        for (var attempt = 0; attempt < 30; attempt++)
        {
            last?.Dispose();
            last = Capture(window);
            if (ok(last))
            {
                return last;
            }

            Dispatcher.UIThread.RunJobs();
            System.Threading.Thread.Sleep(20);
            Dispatcher.UIThread.RunJobs();
        }

        return last!;
    }

    /// <summary>
    /// 256-color SGR background (48;5;196 red) must be painted on screen.
    /// Guards against "clear tail / repaint loses indexed color" regressions.
    /// </summary>
    [AvaloniaFact]
    public void Sgr256Color_BackgroundReachesPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 320, Height = 240 };
        window.Show();
        control.Measure(new Size(320, 240));
        control.Arrange(new Rect(0, 0, 320, 240));

        // Fill row 0 with red background spaces (48;5;196 = #ff0000 in xterm palette).
        Feed(bridge, "\x1b[48;5;196m                    ");
        bridge.MarkDirty();

        using var frame = CaptureUntil(window, bmp =>
        {
            var px = bmp.GetPixel(bmp.Width / 4, 5);
            return px.Red > 180 && px.Green < 80 && px.Blue < 80;
        });

        var px = frame.GetPixel(frame.Width / 4, 5);
        Assert.True(px.Red > 180 && px.Green < 80 && px.Blue < 80, $"expected red 256-color bg, got {px}");

        window.Close();
    }

    /// <summary>
    /// 256-color greyscale ramp (48;5;232..255) must map to distinct dark/light pixels.
    /// </summary>
    [AvaloniaFact]
    public void Sgr256Color_GreyscaleRampReachesPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        // 232 is near-black (#080808), 255 is near-white (#eeeeee).
        Feed(bridge, "\x1b[48;5;232m  \x1b[48;5;255m  \x1b[0m");
        bridge.MarkDirty();

        using var frame = CaptureUntil(window, bmp =>
        {
            var dark = bmp.GetPixel(5, 5);
            return dark.Red < 40 && dark.Green < 40 && dark.Blue < 40;
        });

        // Sample first block (index 232, dark).
        var dark = frame.GetPixel(5, 5);
        Assert.True(dark.Red < 40 && dark.Green < 40 && dark.Blue < 40, $"expected near-black (232), got {dark}");

        // Find a bright pixel in the right half-ish area of first row by scanning.
        // Second block starts at col 2; approximate cell width from arranged grid.
        int cols;
        lock (bridge.AcquireLock()) { cols = bridge.Terminal.Cols; }
        var cellW = Math.Max(1, (int)Math.Ceiling(640.0 / cols));
        var brightX = Math.Min(frame.Width - 2, cellW * 2 + cellW / 2);
        var bright = frame.GetPixel(brightX, 5);
        Assert.True(bright.Red > 200 && bright.Green > 200 && bright.Blue > 200, $"expected near-white (255), got {bright} at x={brightX}");

        window.Close();
    }

    /// <summary>
    /// After shrinking width (narrow reflow), stale glyph pixels must not remain in
    /// the gutter/right area beyond the reflowed content. The canvas/row must be
    /// cleared to default background.
    /// </summary>
    [AvaloniaFact]
    public void NarrowResize_ClearsStalePixelsBeyondNewLayout()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Width = 640, Height = 240, Content = control };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        int colsBefore;
        lock (bridge.AcquireLock()) { colsBefore = bridge.Terminal.Cols; }

        // Fill a long line that will wrap/reflow when narrowed.
        Feed(bridge, new string('W', Math.Max(10, colsBefore - 2)));
        bridge.MarkDirty();
        using var before = CaptureUntil(window, bmp =>
        {
            // Ensure something was rendered (non-background pixels exist on row 0).
            var px = bmp.GetPixel(20, 8);
            return px.Red > 30 || px.Green > 30 || px.Blue > 30;
        });

        // Shrink width significantly.
        window.Width = 260;
        control.Measure(new Size(260, 240));
        control.Arrange(new Rect(0, 0, 260, 240));
        Dispatcher.UIThread.RunJobs();
        bridge.MarkDirty();

        using var after = CaptureUntil(window, bmp => bmp.Width <= 300);

        // The rightmost pixels of the (now smaller) frame must be default background,
        // not stale glyph remnants. Sample a strip near the right/bottom edge.
        for (int x = Math.Max(0, after.Width - 15); x < after.Width - 1; x++)
        {
            for (int y = Math.Max(0, after.Height - 15); y < after.Height - 1; y++)
            {
                var px = after.GetPixel(x, y);
                Assert.True(px.Red < 60 && px.Green < 60 && px.Blue < 60,
                    $"stale/non-background pixel at ({x},{y}) after narrow resize: {px}");
            }
        }

        window.Close();
    }
}
