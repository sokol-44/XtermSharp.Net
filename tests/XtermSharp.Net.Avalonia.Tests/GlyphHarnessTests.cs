using System;
using System.IO;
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
/// Deterministic glyph-harness smoke tests (work item 1215, XtermSharp.Net 0.2.7).
/// Structural invariants + normalized ink diff, with JSON/human diagnostics.
/// </summary>
public sealed class GlyphHarnessTests
{
    private static string CaptureDirectory
    {
        get
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            {
                dir = dir.Parent;
            }

            var path = Path.Combine(dir?.FullName ?? Directory.GetCurrentDirectory(), "artifacts", "glyph-harness");
            Directory.CreateDirectory(path);
            return path;
        }
    }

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
        using var stream = new MemoryStream();
        frame!.Save(stream, new PngBitmapEncoderOptions());
        stream.Position = 0;
        return SKBitmap.Decode(stream);
    }

    private static (SKBitmap Frame, int CellWidth, int CellHeight, int Cols, int Rows) CaptureText(string text)
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 240 };
        window.Show();
        control.Measure(new Size(640, 240));
        control.Arrange(new Rect(0, 0, 640, 240));
        int cols; int rows;
        lock (bridge.AcquireLock()) { cols = bridge.Terminal.Cols; rows = bridge.Terminal.Rows; }
        var cw = (int)Math.Floor(640.0 / cols);
        var ch = (int)Math.Floor(240.0 / rows);
        Feed(bridge, text);
        bridge.MarkDirty();
        var frame = Capture(window);
        window.Close();
        return (frame, cw, ch, cols, rows);
    }

    private static void SavePng(SKBitmap bitmap, string name)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(CaptureDirectory, name), data.ToArray());
    }

    private static string? FindRepoFont()
    {
        // Test-only Fixedsys Excelsior font (not bundled in generated packages).
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            dir = dir.Parent;
        var root = dir?.FullName;
        if (root is null) return null;
        string[] candidates =
        [
            Path.Combine(root, "tests", "XtermSharp.Net.Avalonia.Tests", "TestAssets", "FSEX301.ttf"),
            Path.Combine(root, "src", "XtermSharp.Net.Avalonia", "Assets", "FSEX301.ttf"),
        ];
        foreach (var candidate in candidates)
        {
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    [AvaloniaFact]
    public void Space_HasNoInk_InFirstCell()
    {
        var (frame, cw, ch, _, _) = CaptureText("   \n");
        using (frame)
        {
            using var cell = new SKBitmap(cw, ch);
            for (var y = 0; y < ch; y++)
                for (var x = 0; x < cw; x++)
                    cell.SetPixel(x, y, frame.GetPixel(x, y));

            var ink = GlyphHarness.CompareInk(cell, cell, threshold: 60);
            var lit = GlyphHarness.CompareInk(new SKBitmap(cw, ch), cell, threshold: 60).ActualInkPixels; // compare against blank
            var report = new
            {
                schemaVersion = 1,
                caseId = "space-no-ink",
                @class = "whitespace",
                status = lit == 0 ? "pass" : "fail",
                checks = new { structural = new { pass = lit == 0, actualInkPixels = lit } },
                metrics = new { cellWidthPx = cw, cellHeightPx = ch }
            };
            var json = GlyphHarness.ToJsonLine(report);
            var human = GlyphHarness.HumanSummary("space-no-ink", lit == 0 ? "PASS" : "FAIL", ink, $"actualInkVsBlank={lit}");
            if (lit != 0)
            {
                SavePng(frame, "space-no-ink.actual.png");
                Assert.Fail(json + "\n" + human + "\n" + GlyphHarness.RenderInkProfileAscii(cell));
            }

            Assert.Equal(0, lit);
        }
    }

    [AvaloniaFact]
    public void SameText_Render_IsDeterministicByNormalizedInkMask()
    {
        var (a, cw, ch, _, _) = CaptureText("ABCxyz 0123\n");
        var (b, _, _, _, _) = CaptureText("ABCxyz 0123\n");
        using (a)
        using (b)
        {
            var regionW = Math.Min(a.Width, b.Width);
            var regionH = Math.Min(Math.Min(a.Height, b.Height), ch * 2);
            using var aCrop = new SKBitmap(regionW, regionH);
            using var bCrop = new SKBitmap(regionW, regionH);
            for (var y = 0; y < regionH; y++)
                for (var x = 0; x < regionW; x++)
                {
                    aCrop.SetPixel(x, y, a.GetPixel(x, y));
                    bCrop.SetPixel(x, y, b.GetPixel(x, y));
                }

            var ink = GlyphHarness.CompareInk(aCrop, bCrop, threshold: 60);
            var hashA = GlyphHarness.GradientHash16x16(aCrop, threshold: 60);
            var hashB = GlyphHarness.GradientHash16x16(bCrop, threshold: 60);
            var hashDist = GlyphHarness.HammingDistance(hashA, hashB);
            var status = ink.MaskDifferentPixels == 0 && hashDist == 0 ? "pass" : "fail";
            var report = new
            {
                schemaVersion = 1,
                caseId = "ascii-determinism",
                @class = "ascii",
                status,
                checks = new
                {
                    ink = new { pass = ink.MaskDifferentPixels == 0, ink.TolerantMatchPct, ink.MaskDifferentPixels, ink.ComparedPixels, ink.RefInkPixels, ink.ActualInkPixels, ink.LuminanceDeltaHistogram },
                    hash = new { pass = hashDist == 0, algorithm = "GradientHash16x16", hamming = hashDist, threshold = 0 }
                },
                metrics = new { cellWidthPx = cw, cellHeightPx = ch, regionW, regionH }
            };
            var json = GlyphHarness.ToJsonLine(report);
            var human = GlyphHarness.HumanSummary("ascii-determinism", status.ToUpperInvariant(), ink, $"hashHamming={hashDist}");

            if (ink.MaskDifferentPixels != 0 || hashDist != 0)
            {
                SavePng(a, "ascii-determinism.a.png");
                SavePng(b, "ascii-determinism.b.png");
                Assert.Fail(json + "\n" + human + "\n" + GlyphHarness.RenderAsciiDiff(aCrop, bCrop));
            }

            Assert.Equal(0, ink.MaskDifferentPixels);
            Assert.Equal(0, hashDist);
        }
    }

    [AvaloniaFact]
    public void BoxDrawing_HasInk_AndNoUnexpectedBlankMiddle()
    {
        // Deterministic small box sample (no rig banner).
        var (frame, cw, ch, _, _) = CaptureText("┌─┐\n│ │\n└─┘\n");
        using (frame)
        {
            // Check top-left corner cell has ink.
            var cornerInk = CountCellInk(frame, 0, 0, cw, ch);
            // Check horizontal line cell has ink.
            var hInk = CountCellInk(frame, 1, 0, cw, ch);
            // Check middle of box (space inside) has no ink.
            var middleInk = CountCellInk(frame, 1, 1, cw, ch);

            var pass = cornerInk > 0 && hInk > 0 && middleInk == 0;
            var report = new
            {
                schemaVersion = 1,
                caseId = "box-drawing-basic",
                @class = "box-drawing",
                status = pass ? "pass" : "fail",
                checks = new { structural = new { pass, cornerInk, horizontalInk = hInk, middleInk } },
                metrics = new { cellWidthPx = cw, cellHeightPx = ch }
            };
            var json = GlyphHarness.ToJsonLine(report);

            if (!pass)
            {
                SavePng(frame, "box-drawing-basic.actual.png");
                Assert.Fail(json + $"\ncornerInk={cornerInk} hInk={hInk} middleInk={middleInk}\n" + GlyphHarness.RenderInkProfileAscii(frame, 60, cw * 4, ch * 4));
            }

            Assert.True(cornerInk > 0);
            Assert.True(hInk > 0);
            Assert.Equal(0, middleInk);
        }
    }

    [Fact]
    public void Font_FSEX301_ResolvesExpectedGlyphs_AndMissingCjk()
    {
        var fontPath = FindRepoFont();
        Assert.False(string.IsNullOrWhiteSpace(fontPath), "FSEX301.ttf not found in repo (expected src/XtermSharp.Net.Avalonia/Assets/FSEX301.ttf)");
        using var typeface = SKTypeface.FromFile(fontPath);
        using var font = new SKFont(typeface, 16);

        ushort Glyph(char c) => font.GetGlyph(c);
        ushort GlyphCp(int cp) => font.GetGlyph(cp);

        Assert.NotEqual((ushort)0, Glyph('A'));
        Assert.NotEqual((ushort)0, Glyph(' '));
        Assert.NotEqual((ushort)0, Glyph('┌')); // box drawing present in FSEX
        Assert.NotEqual((ushort)0, Glyph('█')); // block element present in FSEX
        Assert.NotEqual((ushort)0, GlyphCp(0x280B)); // braille ⠋ present in FSEX
        Assert.NotEqual((ushort)0, GlyphCp(0x2764)); // heart present in FSEX (BMP)
        Assert.Equal((ushort)0, Glyph('漢')); // CJK missing in FSEX (known)
        Assert.Equal((ushort)0, Glyph('あ')); // Hiragana missing in FSEX (known)
        Assert.Equal((ushort)0, GlyphCp(0x1F600)); // emoji grinning face missing in FSEX (known)
    }

    [AvaloniaFact]
    public void CjkWideChar_OccupiesTwoCells_AndSpacerHasNoInk()
    {
        // Engine/buffer invariant (3A): wide char consumes 2 columns; spacer cell is zero-width.
        // Rendering is best-effort (font may not have glyph) - we assert structural cell state.
        using var bridge = new TerminalBridge();
        Feed(bridge, "漢A");
        int width0;
        int width1;
        int code0;
        int code1;
        int code2;
        lock (bridge.AcquireLock())
        {
            var line = ((Buffer)bridge.Terminal.Buffer).Lines[0];
            width0 = line[0].Width;
            width1 = line[1].Width;
            code0 = line[0].Code;
            code1 = line[1].Code;
            code2 = line[2].Code;
        }

        Assert.Equal(2, width0);
        Assert.Equal(0, width1);
        Assert.Equal('漢', char.ConvertFromUtf32(code0)[0]);
        Assert.Equal(0, code1); // spacer/null cell
        Assert.Equal('A', (char)code2);
    }

    [AvaloniaFact]
    public void MinimalAndV3Fixtures_FirstCellInkInvariants()
    {
        foreach (var fixture in System.Linq.Enumerable.Concat(GlyphFixtures.MinimalPerClass(), GlyphFixtures.V3Slices()))
        {
            var (frame, cw, ch, _, _) = CaptureText(fixture.Text);
            using (frame)
            {
                var ink = CountCellInk(frame, 0, 0, cw, ch);
                var pass = (!fixture.ExpectInkInFirstCell || ink > 0) && (!fixture.ExpectNoInkInFirstCell || ink == 0);
                if (!pass)
                {
                    SavePng(frame, $"{fixture.Id}.actual.png");
                    var report = new
                    {
                        schemaVersion = 1,
                        caseId = fixture.Id,
                        fixture = fixture.Text,
                        @class = fixture.Class,
                        status = "fail",
                        checks = new { structural = new { pass, firstCellInk = ink, fixture.ExpectInkInFirstCell, fixture.ExpectNoInkInFirstCell } },
                        metrics = new { cellWidthPx = cw, cellHeightPx = ch },
                        notes = new[] { fixture.Notes }
                    };
                    Assert.Fail(GlyphHarness.ToJsonLine(report) + "\n" + GlyphHarness.RenderInkProfileAscii(frame, 60, cw * 4, ch * 2));
                }
            }
        }
    }

    [Fact]
    public void GridState_DeterministicFeed_MatchesExpectedCells()
    {
        // 3B: cell/grid state diff (buffer truth) for deterministic fixture.
        using var bridge = new TerminalBridge();
        Feed(bridge, "A┌漢B");
        lock (bridge.AcquireLock())
        {
            var line = ((Buffer)bridge.Terminal.Buffer).Lines[0];
            Assert.Equal('A', (char)line[0].Code);
            Assert.Equal(1, line[0].Width);
            Assert.Equal('┌', (char)line[1].Code);
            Assert.Equal(1, line[1].Width);
            Assert.Equal('漢', char.ConvertFromUtf32(line[2].Code)[0]);
            Assert.Equal(2, line[2].Width);
            Assert.Equal(0, line[3].Code); // CJK spacer
            Assert.Equal(0, line[3].Width);
            Assert.Equal('B', (char)line[4].Code);
            Assert.Equal(1, line[4].Width);
        }
    }

    [AvaloniaFact]
    public void CjkWideChar_SpacerCellHasNoInk_AndFollowingAsciiHasInk()
    {
        // 3A render invariant: wide glyph may render across cols 0-1; spacer must not be drawn as a separate glyph.
        // When CJK is unresolved, placeholder is drawn in col 0 only and spacer stays blank.
        // When CJK is resolved (e.g. Noto Sans Mono CJK), glyph ink may span col 0-1 but col 2 ('A') must remain intact.
        var (frame, cw, ch, _, _) = CaptureText("漢A\n");
        using (frame)
        {
            var wideInk = CountCellInk(frame, 0, 0, cw, ch);      // may be 0 only if missing glyph
            var spacerInk = CountCellInk(frame, 1, 0, cw, ch);    // may have ink when real wide glyph is rendered
            var asciiInk = CountCellInk(frame, 2, 0, cw, ch);     // 'A' must have ink
            var pass = asciiInk > 0 && (wideInk > 0 || spacerInk == 0);
            var report = new
            {
                schemaVersion = 1,
                caseId = "cjk-spacer-no-ink",
                @class = "cjk-width",
                status = pass ? "pass" : "fail",
                checks = new { structural = new { spacerInk, asciiInk, wideInk, asciiMustHaveInk = true, wideGlyphOrEmptySpacer = true } },
                metrics = new { cellWidthPx = cw, cellHeightPx = ch }
            };
            if (!pass)
            {
                SavePng(frame, "cjk-spacer-no-ink.actual.png");
                Assert.Fail(GlyphHarness.ToJsonLine(report) + "\n" + GlyphHarness.RenderInkProfileAscii(frame, 60, cw * 4, ch * 2));
            }

            Assert.True(asciiInk > 0);
        }
    }

    [Fact]
    public void TopRepoGeneratedGridFixture_WhenPresent_HasExpectedSchema()
    {
        // Optional integration with top-repo generated artifact (gitignored). Skip-safe.
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "XtermSharp.Net.slnx")))
            dir = dir.Parent;
        var repoRoot = dir?.FullName;
        if (repoRoot is null) return;
        var gridPath = Path.GetFullPath(Path.Combine(repoRoot, "..", "tools", ".analysis", "glyph-harness", "lorem-v3.120x45.grid.json"));
        if (!File.Exists(gridPath)) return; // generated artifact not present; skip-safe

        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(gridPath));
        var root = doc.RootElement;
        Assert.Equal(1, root.GetProperty("schemaVersion").GetInt32());
        var source = root.GetProperty("source").GetString();
        Assert.NotNull(source);
        Assert.Contains("xterm", source!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("headless", source!, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(120, root.GetProperty("cols").GetInt32());
        Assert.Equal(45, root.GetProperty("rows").GetInt32());
        Assert.True(root.GetProperty("lines").GetArrayLength() > 0);
    }

    [AvaloniaFact]
    public void V3SectionFixtures_WhenPresent_FirstCellHasInk()
    {
        // Optional integration with top-repo extracted v3 section fixtures (gitignored). Skip-safe.
        var fixtures = GlyphFixtures.TryLoadV3SectionFixtures();
        if (fixtures.Count == 0) return;

        var fontPath = FindRepoFont();
        using var typeface = fontPath is null ? null : SKTypeface.FromFile(fontPath);
        using var font = typeface is null ? null : new SKFont(typeface, 16);

        var checkedCount = 0;
        foreach (var fixture in fixtures)
        {
            var firstRune = System.Text.Rune.GetRuneAt(fixture.Text, 0);
            var glyphKnownMissing = font is not null && font.GetGlyph(firstRune.Value) == 0;
            if (glyphKnownMissing) continue; // known missing in pinned FSEX; not a render-ink failure

            var (frame, cw, ch, _, _) = CaptureText(fixture.Text);
            using (frame)
            {
                var ink = CountCellInk(frame, 0, 0, cw, ch);
                if (ink <= 0)
                {
                    SavePng(frame, $"{fixture.Id}.actual.png");
                    var report = new
                    {
                        schemaVersion = 1,
                        caseId = fixture.Id,
                        @class = fixture.Class,
                        status = "fail",
                        checks = new { structural = new { pass = false, firstCellInk = ink, firstRune = firstRune.Value } },
                        metrics = new { cellWidthPx = cw, cellHeightPx = ch },
                        notes = new[] { fixture.Notes }
                    };
                    Assert.Fail(GlyphHarness.ToJsonLine(report) + "\n" + GlyphHarness.RenderInkProfileAscii(frame, 60, cw * 4, ch * 2));
                }
            }
            checkedCount++;
            if (checkedCount >= 6) break; // keep test runtime bounded
        }

        // If all were missing in pinned font, that's still a valid skip-safe outcome.
        if (fixtures.Count > 0 && checkedCount == 0) return;
        Assert.True(checkedCount > 0);
    }

    [AvaloniaFact]
    public void V3FullPayload_WhenPresent_RendersAndBufferContainsMarkers()
    {
        // 6C-ish smoke (skip-safe): full deterministic v3 payload from top-repo generated artifact.
        var root = GlyphFixtures.FindRepoRoot();
        if (root is null) return;
        var payloadPath = Path.GetFullPath(Path.Combine(root, "..", "tools", ".analysis", "glyph-harness", "lorem-v3.fixture.txt"));
        if (!File.Exists(payloadPath)) return;

        var text = File.ReadAllText(payloadPath);
        Assert.Contains("[LATIN / ASCII]", text);
        Assert.True(text.Length > 100, "v3 payload should not be empty");

        var (frame, cw, ch, cols, rows) = CaptureText(text);
        using (frame)
        {
            // Structural: rendered frame has some ink (not blank).
            var lit = 0;
            var maxY = Math.Min(frame.Height, ch * 4);
            var maxX = Math.Min(frame.Width, cw * Math.Max(1, cols));
            for (var y = 0; y < maxY; y++)
                for (var x = 0; x < maxX; x++)
                    if (GlyphHarness.IsLit(frame.GetPixel(x, y), 60)) lit++;

            var report = new
            {
                schemaVersion = 1,
                caseId = "v3-full-payload-smoke",
                @class = "integration",
                status = lit > 50 ? "pass" : "fail",
                checks = new { structural = new { pass = lit > 50, litPixelsTopRows = lit } },
                metrics = new { cellWidthPx = cw, cellHeightPx = ch, cols, rows }
            };
            if (lit <= 50)
            {
                SavePng(frame, "v3-full-payload-smoke.actual.png");
                Assert.Fail(GlyphHarness.ToJsonLine(report));
            }
        }
    }

    private static int CountCellInk(SKBitmap frame, int cellX, int cellY, int cw, int ch, byte threshold = 60)
    {
        var lit = 0;
        var x0 = cellX * cw;
        var y0 = cellY * ch;
        for (var y = 0; y < ch && y0 + y < frame.Height; y++)
        {
            for (var x = 0; x < cw && x0 + x < frame.Width; x++)
            {
                if (GlyphHarness.IsLit(frame.GetPixel(x0 + x, y0 + y), threshold)) lit++;
            }
        }
        return lit;
    }
}
