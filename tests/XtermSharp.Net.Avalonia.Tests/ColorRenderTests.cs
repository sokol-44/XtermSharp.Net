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
/// Renderer color context: an OSC 11 background override must reach actual pixels
/// (canvas.Clear uses the effective background, not the theme constant) and an
/// OSC 111 reset must restore the theme. Real Skia frames, captured headlessly.
/// </summary>
public sealed class ColorRenderTests
{
    /// <summary>Feeds text into the engine under the terminal lock.</summary>
    /// <param name="bridge">Bridge under test.</param>
    /// <param name="text">VT/UTF-8 text.</param>
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    /// <summary>Captures one headless frame of the window's client area.</summary>
    /// <param name="window">Shown window.</param>
    /// <returns>Decoded bitmap; caller disposes.</returns>
    private static SKBitmap Capture(Window window)
    {
        // Force a render pass before capture: CaptureRenderedFrame returns null when
        // no frame has been drawn yet (the 16 ms frame timer has not fired).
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

    /// <summary>
    /// Captures frames until the bottom-right background pixel satisfies the
    /// predicate (bounded retry): the headless compositor can hand back the
    /// PREVIOUS frame right after InvalidateVisual, so polling with real dispatcher
    /// turns makes the assertion frame-accurate instead of racy.
    /// </summary>
    /// <param name="window">Shown window.</param>
    /// <param name="backgroundOk">Predicate the background pixel must satisfy.</param>
    /// <returns>Matching frame; caller disposes.</returns>
    private static SKBitmap CaptureUntil(Window window, Func<SKColor, bool> backgroundOk)
    {
        SKBitmap? last = null;
        for (var attempt = 0; attempt < 20; attempt++)
        {
            last?.Dispose();
            last = Capture(window);
            var px = last.GetPixel(last.Width - 2, last.Height - 2);
            if (backgroundOk(px))
            {
                return last;
            }

            // Yield to the dispatcher/compositor so a NEW frame is produced.
            Dispatcher.UIThread.RunJobs();
            System.Threading.Thread.Sleep(20);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.NotNull(last);
        var final = last!.GetPixel(last.Width - 2, last.Height - 2);
        Assert.Fail($"background pixel never converged, last={final}");
        return last!; // unreachable
    }

    /// <summary>OSC 11 override paints the canvas background; OSC 111 restores the theme.</summary>
    [AvaloniaFact]
    public void Osc11_BackgroundOverride_ReachesPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 320, Height = 240 };
        window.Show();
        control.Measure(new Size(320, 240));
        control.Arrange(new Rect(0, 0, 320, 240));

        // Override to pure red, then force a repaint.
        Feed(bridge, "\x1b]11;#ff0000\x07");
        bridge.MarkDirty();
        using (var overridden = CaptureUntil(window, px => px.Red > 200 && px.Green < 60 && px.Blue < 60))
        {
            // Bottom-right corner: no glyphs, no cursor — pure canvas background.
            var px = overridden.GetPixel(overridden.Width - 2, overridden.Height - 2);
            Assert.True(px.Red > 200 && px.Green < 60 && px.Blue < 60,
                $"expected red override background, got {px}");
        }

        // Reset: theme background (black) must return.
        Feed(bridge, "\x1b]111\x07");
        bridge.MarkDirty();
        using (var restored = CaptureUntil(window, px => px.Red < 60 && px.Green < 60 && px.Blue < 60))
        {
            var px = restored.GetPixel(restored.Width - 2, restored.Height - 2);
            Assert.True(px.Red < 60 && px.Green < 60 && px.Blue < 60,
                $"expected dark theme background, got {px}");
        }

        window.Close();
    }

    /// <summary>OSC 4 palette mutation bumps ColorVersion (renderer cache key) and repaints safely.</summary>
    [AvaloniaFact]
    public void Osc4_PaletteChange_RepaintsWithoutCrash()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 320, Height = 240 };
        window.Show();
        control.Measure(new Size(320, 240));
        control.Arrange(new Rect(0, 0, 320, 240));

        // Red palette entry 1 + red text using it; the frame must render (no exception).
        Feed(bridge, "\x1b]4;1;#ff0000\x07\x1b[31mRED\x1b[0m");
        bridge.MarkDirty();
        using var frame = Capture(window);
        Assert.True(frame.Width > 0);

        window.Close();
    }
}
