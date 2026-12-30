using System;
using System.Drawing;
using System.Text;
using SkiaSharp;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// WinForms render-side resize regression: a width shrink/reflow must clear the
/// frame to background and must not leave stale glyph pixels beyond the new layout.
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

    [Fact]
    public void NarrowResize_ClearsStalePixelsBeyondNewLayout()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            int colsBefore;
            lock (bridge.AcquireLock())
            {
                colsBefore = bridge.Terminal.Cols;
            }

            Feed(bridge, new string('W', Math.Max(10, colsBefore - 2)));

            using (var before = control.RenderFrameToBitmap(640, 240))
            {
                Assert.True(HasNonBackgroundPixel(before), "expected rendered content before resize");
            }

            control.Size = new Size(260, 240);

            int colsAfter;
            lock (bridge.AcquireLock())
            {
                colsAfter = bridge.Terminal.Cols;
            }

            Assert.True(colsAfter < colsBefore, $"expected narrower grid: before={colsBefore} after={colsAfter}");

            using var after = control.RenderFrameToBitmap(260, 240);
            for (var x = Math.Max(0, after.Width - 15); x < after.Width - 1; x++)
            {
                for (var y = Math.Max(0, after.Height - 15); y < after.Height - 1; y++)
                {
                    var px = after.GetPixel(x, y);
                    Assert.True(
                        px.Red < 60 && px.Green < 60 && px.Blue < 60,
                        $"stale/non-background pixel at ({x},{y}) after narrow resize: {px}");
                }
            }
        }, width: 640, height: 240);
    }

    private static bool HasNonBackgroundPixel(SKBitmap bitmap)
    {
        for (var y = 0; y < Math.Min(bitmap.Height, 40); y++)
        {
            for (var x = 0; x < Math.Min(bitmap.Width, 200); x++)
            {
                var px = bitmap.GetPixel(x, y);
                if (px.Red > 30 || px.Green > 30 || px.Blue > 30)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
