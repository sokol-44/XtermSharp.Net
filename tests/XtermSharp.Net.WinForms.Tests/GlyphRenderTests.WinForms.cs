using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using SkiaSharp;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// WinForms glyph-render baseline: renders through the real control's snapshot,
/// palette and Skia renderer path (via the internal frame seam) and asserts on
/// actual pixels rather than only buffer cells.
/// </summary>
public sealed class GlyphRenderTests
{
    /// <summary>ASCII banner sample used for the pixel-lit baseline.</summary>
    private const string Sample = "Linux debian2 6.12.111+deb13-amd64 #1 SMP PREEMPT_DYNAMIC Debian";

    /// <summary>Drift-tolerant expectation for the banner prefix (kernel versions move).</summary>
    private static readonly Regex SamplePattern =
        new(@"^Linux debian2 [0-9.]+\+[a-z0-9]+-amd64 #[0-9]+ SMP PREEMPT_DYNAMIC Debian");

    /// <summary>
    /// The engine's concrete buffer; the public <see cref="ITerminalBuffer"/> view
    /// exposes cells but not the packed line model used here.
    /// </summary>
    /// <param name="bridge">Bridge under test.</param>
    /// <returns>Concrete buffer; caller must hold <see cref="TerminalBridge.AcquireLock"/>.</returns>
    private static Buffer BufferOf(TerminalBridge bridge) => (Buffer)bridge.Terminal.Buffer;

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

    /// <summary>Gitignored capture directory resolved from the solution root.</summary>
    private static string CaptureDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            {
                dir = dir.Parent;
            }

            var path = Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "artifacts", "test-captures");
            Directory.CreateDirectory(path);
            return path;
        }
    }

    /// <summary>Counts pixels whose luminance exceeds the threshold.</summary>
    private static int CountLitPixels(SKBitmap bitmap, byte threshold = 60, int maxWidth = int.MaxValue, int maxHeight = int.MaxValue)
    {
        var lit = 0;
        var h = Math.Min(bitmap.Height, maxHeight);
        var w = Math.Min(bitmap.Width, maxWidth);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var px = bitmap.GetPixel(x, y);
                var lum = (px.Red * 30 + px.Green * 59 + px.Blue * 11) / 100;
                if (lum > threshold)
                {
                    lit++;
                }
            }
        }

        return lit;
    }

    /// <summary>Captures one rendered frame of arbitrary text plus its cell geometry.</summary>
    /// <param name="text">VT/UTF-8 text to render.</param>
    /// <param name="width">Control/bitmap width.</param>
    /// <param name="height">Control/bitmap height.</param>
    /// <returns>Frame, cell width and cell height in pixels.</returns>
    private static (SKBitmap Frame, int CellWidth, int CellHeight) CaptureText(string text, int width = 640, int height = 240)
    {
        using var bridge = new TerminalBridge();
        SKBitmap? frame = null;
        var cellWidth = 1;
        var cellHeight = 1;
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, text);
            var metrics = control.CellMetrics;
            cellWidth = Math.Max(1, (int)metrics.Width);
            cellHeight = Math.Max(1, (int)metrics.Height);
            frame = control.RenderFrameToBitmap(width, height);
        }, width, height);
        return (frame!, cellWidth, cellHeight);
    }

    /// <summary>Writes a captured frame to the gitignored capture directory.</summary>
    /// <param name="frame">Frame to encode.</param>
    /// <param name="name">File name.</param>
    private static void SavePng(SKBitmap frame, string name)
    {
        using var image = SKImage.FromBitmap(frame);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(CaptureDirectory, name), data.ToArray());
    }

    /// <summary>Dumps a buffer row as compact cell hex (code/rune) for drift diagnostics.</summary>
    private static string DumpRowHex(Buffer buffer, int row)
    {
        if (row < 0 || row >= buffer.Lines.Length) return "<row-out-of-range>";
        var line = buffer.Lines[row];
        var sb = new StringBuilder();
        for (var i = 0; i < line.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(line[i].Code.ToString("X"));
        }
        return sb.ToString();
    }

    /// <summary>Captured text reaches the buffer and lights real Skia pixels.</summary>
    [Fact]
    public void SampleText_RendersGlyphPixels()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, Sample);
            string rowText;
            string renderedText;
            int cols;
            lock (bridge.AcquireLock())
            {
                var buffer = BufferOf(bridge);
                cols = bridge.Terminal.Cols;
                rowText = buffer.Lines[0].TranslateToString(true).ToString() ?? string.Empty;

                // Font metrics can wrap the fixed sample; reconstruct rendered text.
                var sb = new StringBuilder();
                for (var row = 0; row < buffer.Lines.Length && sb.Length < Sample.Length; row++)
                {
                    sb.Append(buffer.Lines[row].TranslateToString(true).ToString() ?? string.Empty);
                }

                renderedText = sb.ToString();
            }

            Assert.True(cols > 0, "terminal cols must be positive");
            Assert.True(
                SamplePattern.IsMatch(renderedText),
                $"Rendered text mismatch. cols={cols} row0='{rowText}' rendered='{renderedText}' " +
                $"hex0={DumpRowHex(BufferOf(bridge), 0)} hex1={DumpRowHex(BufferOf(bridge), 1)}");

            using var frame = control.RenderFrameToBitmap(640, 240);
            SavePng(frame, "baseline-sample-winforms.png");

            var lit = CountLitPixels(frame, threshold: 60, maxWidth: 600, maxHeight: 80);
            Assert.True(lit > 100, $"expected glyph pixels in first rows, got {lit}");
            Assert.True(File.Exists(Path.Combine(CaptureDirectory, "baseline-sample-winforms.png")));
        });
    }

    /// <summary>
    /// NStack's Rune.ToString() pads ASCII to four UTF-16 chars with NULs - the tofu
    /// root cause. Converting <c>Code</c> yields exactly one char.
    /// </summary>
    [Fact]
    public void CellCode_ConvertFromUtf32_YieldsSingleCharWithoutNuls()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "L");
        string padded;
        int code;
        lock (bridge.AcquireLock())
        {
            var cell = BufferOf(bridge).Lines[0][0];
            padded = cell.Rune.ToString() ?? string.Empty;
            code = cell.Code;
        }

        Assert.Contains('\0', padded);
        var converted = char.ConvertFromUtf32(code);
        Assert.Equal("L", converted);
        Assert.DoesNotContain('\0', converted);
    }

    /// <summary>Adjacent identical glyphs must have identical pixels, one per cell.</summary>
    [Fact]
    public void RepeatedGlyphs_OnePerCell_NoTofuBoxes()
    {
        var (frame, cw, ch) = CaptureText("LLLLLLLLLL");
        using (frame)
        {
            for (var cell = 1; cell < 4; cell++)
            {
                for (var y = 0; y < ch; y++)
                {
                    for (var x = 0; x < cw; x++)
                    {
                        var first = frame.GetPixel(x, y);
                        var next = frame.GetPixel(cell * cw + x, y);
                        Assert.True(
                            first == next,
                            $"cell 0 and cell {cell} differ at ({x},{y}): {first} vs {next}");
                    }
                }
            }
        }
    }

    /// <summary>A wide glyph occupies two cells and the following ASCII lands in cell 3.</summary>
    [Fact]
    public void WideGlyph_FollowingAsciiLandsInNextCell()
    {
        using (var bridge = new TerminalBridge())
        {
            Feed(bridge, "A\u4E2DB");
            lock (bridge.AcquireLock())
            {
                var line = BufferOf(bridge).Lines[0];
                Assert.Equal(2, line[1].Width);
                Assert.Equal(0, line[2].Width);
                Assert.Equal('B', (char)line[3].Code);
            }
        }

        var (frame, cw, ch) = CaptureText("A\u4E2DB");
        using (frame)
        {
            var lit = 0;
            for (var y = 0; y < ch; y++)
            {
                for (var x = 0; x < cw; x++)
                {
                    var px = frame.GetPixel(3 * cw + x, y);
                    if (px.Red > 60 || px.Green > 60 || px.Blue > 60)
                    {
                        lit++;
                    }
                }
            }

            Assert.True(lit > 5, $"expected 'B' pixels in cell 3, got {lit}");
        }
    }

    /// <summary>Underline stroke mode must not leak into the next frame.</summary>
    [Fact]
    public void UnderlinedRun_DoesNotLeakStrokeIntoNextFrame()
    {
        var (before, _, ch) = CaptureText("L\n");
        using (before)
        {
            var (middle, _, _) = CaptureText("\x1b[4mL\x1b[0m\n");
            using (middle)
            {
                var (after, _, _) = CaptureText("L\n");
                using (after)
                {
                    for (var y = 0; y < ch; y++)
                    {
                        for (var x = 0; x < before.Width; x++)
                        {
                            var a = before.GetPixel(x, y);
                            var b = after.GetPixel(x, y);
                            Assert.True(a == b, $"stroke leaked at ({x},{y}): {a} vs {b}");
                        }
                    }
                }
            }
        }
    }

    /// <summary>Spaces produce no foreground ink mask.</summary>
    [Fact]
    public void Space_RendersNoInkMask()
    {
        var (frame, cw, ch) = CaptureText("   \n");
        using (frame)
        {
            var lit = CountLitPixels(frame, threshold: 60, maxWidth: cw * 3, maxHeight: ch);
            Assert.Equal(0, lit);
        }
    }

    /// <summary>Full block should produce dense ink in its cell.</summary>
    [Fact]
    public void FullBlock_RendersDenseInk()
    {
        var (frame, cw, ch) = CaptureText("\u2588\n");
        using (frame)
        {
            var lit = CountLitPixels(frame, threshold: 60, maxWidth: cw, maxHeight: ch);
            Assert.True(lit > (cw * ch) / 4, $"expected dense full-block ink, got {lit}/{cw * ch}");
        }
    }
}
