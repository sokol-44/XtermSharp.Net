using System;
using System.Text;
using SkiaSharp;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// WinForms renderer color context: OSC 11/111 background overrides and OSC 4
/// palette changes must reach actual pixels through the real control snapshot path.
/// </summary>
public sealed class ColorRenderTests
{
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    [Fact]
    public void Osc11_BackgroundOverride_ReachesPixels()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, "\x1b]11;#ff0000\x07");
            using (var overridden = control.RenderFrameToBitmap(320, 240))
            {
                var px = overridden.GetPixel(overridden.Width - 2, overridden.Height - 2);
                Assert.True(
                    px.Red > 200 && px.Green < 60 && px.Blue < 60,
                    $"expected red override background, got {px}");
            }

            Feed(bridge, "\x1b]111\x07");
            using (var restored = control.RenderFrameToBitmap(320, 240))
            {
                var px = restored.GetPixel(restored.Width - 2, restored.Height - 2);
                Assert.True(
                    px.Red < 60 && px.Green < 60 && px.Blue < 60,
                    $"expected dark theme background, got {px}");
            }
        }, width: 320, height: 240);
    }

    [Fact]
    public void Osc4_PaletteChange_RepaintsWithoutCrash()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, "\x1b]4;1;#ff0000\x07\x1b[31mRED\x1b[0m");
            using var frame = control.RenderFrameToBitmap(320, 240);
            Assert.True(frame.Width > 0);

            var metrics = control.CellMetrics;
            var maxWidth = Math.Min(frame.Width, (int)Math.Ceiling(metrics.Width * 3));
            var maxHeight = Math.Min(frame.Height, (int)Math.Ceiling(metrics.Height));
            var redPixels = 0;
            for (var y = 0; y < maxHeight; y++)
            {
                for (var x = 0; x < maxWidth; x++)
                {
                    var px = frame.GetPixel(x, y);
                    if (px.Red > 150 && px.Green < 100 && px.Blue < 100)
                    {
                        redPixels++;
                    }
                }
            }

            Assert.True(redPixels > 5, $"expected OSC 4 red glyph pixels, got {redPixels}");
        }, width: 320, height: 240);
    }

    [Fact]
    public void Sgr256Color_BackgroundReachesPixels()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, "\x1b[48;5;196m                    ");
            using var frame = control.RenderFrameToBitmap(320, 240);
            var px = frame.GetPixel(frame.Width / 4, 5);
            Assert.True(px.Red > 180 && px.Green < 80 && px.Blue < 80, $"expected red 256-color bg, got {px}");
        }, width: 320, height: 240);
    }

    [Fact]
    public void Sgr256Color_GreyscaleRampReachesPixels()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, "\x1b[48;5;232m  \x1b[48;5;255m  \x1b[0m");
            using var frame = control.RenderFrameToBitmap(640, 240);

            var dark = frame.GetPixel(5, 5);
            Assert.True(dark.Red < 40 && dark.Green < 40 && dark.Blue < 40, $"expected near-black (232), got {dark}");

            var cellW = Math.Max(1, (int)Math.Ceiling(control.CellMetrics.Width));
            var brightX = Math.Min(frame.Width - 2, cellW * 2 + cellW / 2);
            var bright = frame.GetPixel(brightX, 5);
            Assert.True(
                bright.Red > 200 && bright.Green > 200 && bright.Blue > 200,
                $"expected near-white (255), got {bright} at x={brightX}");
        }, width: 640, height: 240);
    }
}
