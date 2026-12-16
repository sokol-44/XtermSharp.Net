using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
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
/// Glyph-render baseline: the buffer is not the right place to look for a glyph
/// bug (text can be correct while the frame paints boxes), so these tests capture
/// real Skia pixels and compare cell-sized regions.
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

    /// <summary>
    /// Gitignored capture directory (<c>artifacts/test-captures</c>), resolved by
    /// walking up to the solution root so the path is stable for any test host.
    /// </summary>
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

    /// <summary>Captures one headless frame after forcing a fresh render pass.</summary>
    /// <param name="window">Shown window.</param>
    /// <returns>Decoded bitmap; caller disposes.</returns>
    private static SKBitmap Capture(Window window)
    {
        // The headless compositor can hand back the previous frame right after
        // InvalidateVisual, so run the dispatcher on both sides of the invalidation.
        Dispatcher.UIThread.RunJobs();
        window.InvalidateVisual();
        Dispatcher.UIThread.RunJobs();
        var frame = window.CaptureRenderedFrame() ?? window.GetLastRenderedFrame();
        Assert.NotNull(frame);
        using var stream = new MemoryStream();
        frame!.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    /// <summary>Captures one frame of arbitrary text plus its cell geometry.</summary>
    /// <param name="text">VT/UTF-8 text to render.</param>
    /// <returns>Frame, cell width and cell height in pixels.</returns>
    private static (SKBitmap Frame, int CellWidth, int CellHeight) CaptureText(string text)
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));
        // Cell metrics from the arranged grid (renderer uses these pixel cells).
        int cols; int rows;
        lock (bridge.AcquireLock()) { cols = bridge.Terminal.Cols; rows = bridge.Terminal.Rows; }
        // Use floor (actual rendered cell size), not ceil of window/cols (which can
        // overshoot by 1px and bleed into the adjacent cell/row, e.g. cursor).
        var cw = (int)Math.Floor(640.0 / cols);
        var ch = (int)Math.Floor(240.0 / rows);
        Feed(bridge, text);
        bridge.MarkDirty();
        var frame = Capture(window);
        window.Close();
        return (frame, cw, ch);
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
        var sb = new System.Text.StringBuilder();
        for (var i = 0; i < line.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(line[i].Code.ToString("X"));
        }
        return sb.ToString();
    }

    /// <summary>Captured text reaches the buffer with the expected content and lights real pixels.</summary>
    [AvaloniaFact]
    public void SampleText_CapturesPngWithGlyphPixels()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));

        Feed(bridge, Sample);
        string rowText;
        string renderedText;
        int cols;
        lock (bridge.AcquireLock())
        {
            var buffer = BufferOf(bridge);
            cols = bridge.Terminal.Cols;
            rowText = buffer.Lines[0].TranslateToString(true).ToString() ?? string.Empty;

            // Font metrics differ across OS/font fallback (Linux may resolve fewer cols
            // for the same pixel width), so the fixed sample may wrap. Reconstruct the
            // rendered text from wrapped rows instead of assuming it fits row 0.
            var sb = new System.Text.StringBuilder();
            for (var row = 0; row < buffer.Lines.Length && sb.Length < Sample.Length; row++)
            {
                sb.Append(buffer.Lines[row].TranslateToString(true).ToString() ?? string.Empty);
            }

            renderedText = sb.ToString();
        }

        // Buffer text alone is insufficient (tofu can be painted while the buffer
        // stays correct); the pixel count below catches a glyphless frame.
        Assert.True(cols > 0, "terminal cols must be positive");
        Assert.True(SamplePattern.IsMatch(renderedText),
            $"Rendered text mismatch. cols={cols} row0='{rowText}' rendered='{renderedText}' hex0={DumpRowHex(BufferOf(bridge), 0)} hex1={DumpRowHex(BufferOf(bridge), 1)}");
        bridge.MarkDirty();
        using var frame = Capture(window);

        var path = Path.Combine(CaptureDirectory, "baseline-sample.png");
        SavePng(frame, "baseline-sample.png");

        // Count lit pixels in the first screen rows: background is black,
        // foreground #BBBBBB. A blank/glyphless frame cannot pass this baseline.
        var lit = 0;
        for (var y = 0; y < Math.Min(80, frame.Height); y++)
        {
            for (var x = 0; x < Math.Min(600, frame.Width); x++)
            {
                var px = frame.GetPixel(x, y);
                if (px.Red > 60 || px.Green > 60 || px.Blue > 60)
                {
                    lit++;
                }
            }
        }

        Assert.True(lit > 100, $"expected glyph pixels in first rows, got {lit}; PNG={path}");
        Assert.True(File.Exists(path));
        window.Close();
    }

    /// <summary>
    /// NStack's Rune.ToString() pads ASCII to four UTF-16 chars with NULs — the tofu
    /// root cause. Converting <c>Code</c> yields exactly one char.
    /// </summary>
    [AvaloniaFact]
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

        Assert.Contains('\0', padded); // pins the upstream quirk the renderer must avoid
        var converted = char.ConvertFromUtf32(code);
        Assert.Equal("L", converted);
        Assert.DoesNotContain('\0', converted);
    }

    /// <summary>
    /// Adjacent identical glyphs must have identical pixels; tofu boxes after every
    /// letter would break the cell-to-cell comparison.
    /// </summary>
    [AvaloniaFact]
    public void RepeatedGlyphs_OnePerCell_NoTofuBoxes()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "LLLLLLLLLL");
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));
        bridge.MarkDirty();
        using var frame = Capture(window);

        int cols, rows;
        lock (bridge.AcquireLock())
        {
            cols = Math.Max(1, bridge.Terminal.Cols);
            rows = Math.Max(1, bridge.Terminal.Rows);
        }

        var cw = (int)Math.Round(frame.Width / (double)cols);
        var ch = (int)Math.Round(frame.Height / (double)rows);

        for (var cell = 1; cell < 4; cell++)
        {
            for (var y = 0; y < ch; y++)
            {
                for (var x = 0; x < cw; x++)
                {
                    var first = frame.GetPixel(x, y);
                    var next = frame.GetPixel(cell * cw + x, y);
                    Assert.True(first == next,
                        $"cell 0 and cell {cell} differ at ({x},{y}): {first} vs {next}");
                }
            }
        }

        window.Close();
    }

    /// <summary>
    /// Per-glyph cell positioning (no cumulative advance drift): a wide glyph
    /// occupies two cells and the following ASCII glyph lands in the next cell.
    /// </summary>
    [AvaloniaFact]
    public void WideGlyph_FollowingAsciiLandsInNextCell()
    {
        using (var bridge = new TerminalBridge())
        {
            Feed(bridge, "A中B");
            lock (bridge.AcquireLock())
            {
                var line = BufferOf(bridge).Lines[0];
                Assert.Equal(2, line[1].Width);
                Assert.Equal(0, line[2].Width);
                Assert.Equal('B', (char)line[3].Code);
            }
        }

        var (frame, cw, _) = CaptureText("A中B");
        using (frame)
        {
            var lit = 0;
            for (var y = 0; y < 17; y++)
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

    /// <summary>
    /// Underline stroke mode must not leak into later frames: a plain render after a
    /// decorated one must match the original plain render pixel-for-pixel. The
    /// trailing newline moves the cursor off row 0 so blink cannot skew it.
    /// </summary>
    [AvaloniaFact]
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

    /// <summary>Spaces produce no foreground ink mask (1215 geometric invariant).</summary>
    [AvaloniaFact]
    public void Space_RendersNoInkMask()
    {
        var (frame, cw, ch) = CaptureText("   \n");
        using (frame)
        {
            var lit = GlyphCompare.CountLitPixels(frame, threshold: 60, maxWidth: cw * 3, maxHeight: ch);
            Assert.Equal(0, lit);
        }
    }

    /// <summary>Full block should produce dense ink in its cell (1215 geometric invariant).</summary>
    [AvaloniaFact]
    public void FullBlock_RendersDenseInk()
    {
        var (frame, cw, ch) = CaptureText("\u2588\n");
        using (frame)
        {
            var lit = GlyphCompare.CountLitPixels(frame, threshold: 60, maxWidth: cw, maxHeight: ch);
            Assert.True(lit > (cw * ch) / 4, $"expected dense full-block ink, got {lit}/{cw * ch}");
        }
    }
}
