using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using XtermSharp.Net;
using XtermSharp.Net.Avalonia.Bridge;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Bridge feed/resize/dirty-flag contract and engine response routing, exercised
/// against <see cref="FakeTransport"/> (no network). Also pins the vttest
/// first-screen sequence set observed on the live rig.
/// </summary>
public sealed class TerminalBridgeTests
{
    /// <summary>
    /// The engine's concrete buffer (line/scrollback state); the public
    /// <see cref="ITerminalBuffer"/> view is read-only, so behaviour checks use the
    /// internal type through the assembly's InternalsVisibleTo grant.
    /// </summary>
    /// <param name="bridge">Bridge under test.</param>
    /// <returns>Concrete buffer; caller must hold <see cref="TerminalBridge.AcquireLock"/>.</returns>
    private static Buffer BufferOf(TerminalBridge bridge) => (Buffer)bridge.Terminal.Buffer;

    /// <summary>Feed lands in the engine buffer; dirty flag is set and consumed once.</summary>
    [Fact]
    public void Feed_UpdatesBuffer_AndDirtyFlag()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Assert.True(bridge.ConsumeDirty()); // initial frame is dirty

        transport.Emit("hello"u8.ToArray());

        Assert.True(bridge.ConsumeDirty());
        Assert.False(bridge.ConsumeDirty()); // consumed exactly once
        lock (bridge.AcquireLock())
        {
            var line = BufferOf(bridge).Lines[0].TranslateToString(trimRight: true).ToString();
            Assert.Equal("hello", line);
        }
    }

    /// <summary>Resize changes the grid and notifies the transport exactly once per change.</summary>
    [Fact]
    public void Resize_NotifiesRemote_OncePerChange()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        bridge.NotifyViewportResized(100, 30, 800, 600);
        bridge.NotifyViewportResized(100, 30, 800, 600); // no-op: same grid

        var resize = Assert.Single(transport.Resizes);
        Assert.Equal((100, 30, 800, 600), resize);
        lock (bridge.AcquireLock())
        {
            Assert.Equal(100, bridge.Terminal.Cols);
            Assert.Equal(30, bridge.Terminal.Rows);
        }
    }

    /// <summary>Engine responses (DSR cursor position report) route to the transport.</summary>
    [Fact]
    public void DeviceStatusReport_RoutesToTransport()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        // CSI 6 n → engine must answer CSI row;col R (1-based).
        transport.Emit("\x1b[6n"u8.ToArray());

        // Reply path is synchronous in this bridge, but keep a bounded wait so a
        // future async hop does not turn the test into a flake.
        var sw = Stopwatch.StartNew();
        while (transport.Sent.Count == 0 && sw.Elapsed < TimeSpan.FromSeconds(5))
        {
            Thread.Sleep(1);
        }

        var response = Assert.Single(transport.Sent);
        Assert.Equal("\x1b[1;1R", Encoding.ASCII.GetString(response));
    }

    /// <summary>
    /// Large packets are fed in lock-released slices; the parser state machine must
    /// survive slice boundaries mid-sequence. A 12 KB packet of interleaved text,
    /// SGR and CJK must land byte-perfect.
    /// </summary>
    [Fact]
    public void Feed_LargePacket_SlicedMidSequence_ParsesCorrectly()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        // ~12 KB: forces multiple 512-byte slices with arbitrary boundaries.
        var chunk = Encoding.UTF8.GetBytes("abc\x1b[31m漢字\x1b[0m def\r\n");
        var packet = new byte[chunk.Length * 300];
        for (var i = 0; i < 300; i++)
        {
            chunk.CopyTo(packet, i * chunk.Length);
        }

        transport.Emit(packet);

        lock (bridge.AcquireLock())
        {
            // Assert cell-by-cell: a broken slice boundary would corrupt colors or
            // split glyphs; wide-glyph spacers (Width=0) are not text.
            var lines = BufferOf(bridge).Lines;
            var row = lines[^2]; // last written row (cursor sits on the next)
            Assert.Equal('a', (char)row[0].Code);
            Assert.Equal('b', (char)row[1].Code);
            Assert.Equal('c', (char)row[2].Code);
            Assert.Equal(0x6F22, row[3].Code); // 漢
            Assert.Equal(2, row[3].Width);     // wide glyph intact
            Assert.Equal(0, row[4].Width);     // spacer
            Assert.Equal(0x5B57, row[5].Code); // 字
            Assert.Equal(2, row[5].Width);
            Assert.Equal(' ', (char)row[7].Code);
            Assert.Equal('d', (char)row[8].Code);
            Assert.Equal(0, (row[0].Attribute >> 18) & 0xff); // SGR reset applied (no flags)
        }
    }

    /// <summary>UTF-8 multibyte sequence split across two callbacks still decodes.</summary>
    [Fact]
    public void Feed_SplitUtf8AcrossPackets_Decodes()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        var bytes = Encoding.UTF8.GetBytes("x漢y");
        // Split inside 漢 (E6 BC A2): first packet ends after E6 BC.
        transport.Emit(bytes[..4]);
        transport.Emit(bytes[4..]);

        lock (bridge.AcquireLock())
        {
            var row = BufferOf(bridge).Lines[0];
            Assert.Equal('x', (char)row[0].Code);
            Assert.Equal(0x6F22, row[1].Code); // full glyph, not a replacement char
            Assert.Equal(2, row[1].Width);
            Assert.Equal(0, row[2].Width);     // spacer
            Assert.Equal('y', (char)row[3].Code);
            Assert.Equal(4, BufferOf(bridge).X);
        }
    }

    /// <summary>User input forwards verbatim to the transport.</summary>
    [Fact]
    public void SendUserInput_ForwardsBytes()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        bridge.SendUserInput("ls\r"u8);

        Assert.Equal("ls\r"u8.ToArray(), Assert.Single(transport.Sent));
    }

    /// <summary>OSC title changes surface via TitleChanged; BEL via BellRang.</summary>
    [Fact]
    public void TitleAndBell_EventsRaised()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        string? title = null;
        var bells = 0;
        bridge.TitleChanged += t => title = t;
        bridge.BellRang += () => bells++;

        transport.Emit(Encoding.UTF8.GetBytes("\x1b]0;my title\x07\x07"));

        Assert.Equal("my title", title);
        // OSC terminator BEL is consumed by the parser; only the standalone BEL rings.
        Assert.Equal(1, bells);
    }

    /// <summary>Disconnect appends a visible notice to the buffer.</summary>
    [Fact]
    public void Disconnect_AppendsNotice()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        transport.Drop();
        bridge.ConsumeDirty();

        lock (bridge.AcquireLock())
        {
            // Notice starts with CRLF: it lands on row 1, below the (empty) cursor row.
            var text = BufferOf(bridge).Lines[1].TranslateToString(trimRight: true).ToString();
            Assert.Contains("connection closed", text);
        }
    }

    /// <summary>Dispose detaches: later transport events must not touch the engine.</summary>
    [Fact]
    public void Dispose_DetachesEvents()
    {
        var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        bridge.Dispose();
        bridge.ConsumeDirty();

        transport.Emit("after dispose"u8.ToArray());

        Assert.False(bridge.ConsumeDirty()); // no feed happened
    }

    /// <summary>A second <see cref="TerminalBridge.Attach"/> is rejected (one bridge per connection).</summary>
    [Fact]
    public void Attach_Twice_Throws()
    {
        using var bridge = new TerminalBridge();
        bridge.Attach(new FakeTransport());

        Assert.Throws<InvalidOperationException>(() => bridge.Attach(new FakeTransport()));
    }

    /// <summary>
    /// vttest 2.7 first-screen burst: DEC private-mode resets, scroll-region reset,
    /// SGR reset, charset select, ED clear and absolute cursor positioning. The
    /// engine must parse all of it and leave the cursor where vttest puts it.
    /// </summary>
    [Fact]
    public void VttestFirstScreen_ParsesCleanly()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        transport.Emit(Encoding.UTF8.GetBytes(
            "\x1b[0c\x1b[?1l\x1b[?3l\x1b[?4l\x1b[?5l\x1b[?6l\x1b[?7h\x1b[?8l\x1b[?40h\x1b[?45l" +
            "\x1b[r\x1b[0m\x1bG\x1b[2J\x1b[3;10HVT100 test program, version 2.7 (20241208)" +
            "\x1b[4;10HLine speed 38400bd \x1b[5;10HChoose test type:\x1b[6;1H\x1b[0J"));

        lock (bridge.AcquireLock())
        {
            var buffer = BufferOf(bridge);
            // Burst ends with CSI 6;1H + ED: cursor at row 6 col 1 (zero-based 5,0).
            Assert.Equal(0, buffer.X);
            Assert.Equal(5, buffer.Y);
            Assert.Contains("VT100 test program", buffer.Lines[2].TranslateToString(true).ToString());
            Assert.Contains("Choose test type:", buffer.Lines[4].TranslateToString(true).ToString());
            Assert.True(bridge.Terminal.Wraparound); // ?7h
        }
    }

    /// <summary>DECCKM mode flag flips with CSI ?1h/l — KeyMapper depends on it.</summary>
    [Fact]
    public void ApplicationCursorMode_TracksDecckm()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        transport.Emit("\x1b[?1h"u8.ToArray());
        lock (bridge.AcquireLock())
        {
            Assert.True(bridge.Terminal.ApplicationCursor);
        }

        transport.Emit("\x1b[?1l"u8.ToArray());
        lock (bridge.AcquireLock())
        {
            Assert.False(bridge.Terminal.ApplicationCursor);
        }
    }

    /// <summary>Bracketed paste mode flag tracks CSI ?2004h/l — the paste path depends on it.</summary>
    [Fact]
    public void BracketedPasteMode_TracksMode()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        transport.Emit("\x1b[?2004h"u8.ToArray());
        lock (bridge.AcquireLock())
        {
            Assert.True(bridge.Terminal.BracketedPasteMode);
        }

        transport.Emit("\x1b[?2004l"u8.ToArray());
        lock (bridge.AcquireLock())
        {
            Assert.False(bridge.Terminal.BracketedPasteMode);
        }
    }

    /// <summary>ClearScrollback drops history but keeps the visible screen and cursor.</summary>
    [Fact]
    public void ClearScrollback_KeepsViewport_DropsHistory()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        // 60 CRLF-terminated lines on a 24-row grid → 37 history rows (YBase).
        transport.Emit(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(1, 60).Select(i => $"line {i}\r\n"))));
        lock (bridge.AcquireLock())
        {
            Assert.True(BufferOf(bridge).YBase > 0);
        }

        bridge.ConsumeDirty();
        bridge.ClearScrollback();

        Assert.True(bridge.ConsumeDirty()); // repaint scheduled
        lock (bridge.AcquireLock())
        {
            var buffer = BufferOf(bridge);
            Assert.Equal(0, buffer.YBase);
            Assert.Equal(0, buffer.YDisp);
            Assert.Equal(bridge.Terminal.Rows, buffer.Lines.Length); // exactly the viewport
            Assert.Contains("line 60", buffer.Lines[^2].TranslateToString(true).ToString()); // last row = blank cursor row
        }
    }

    /// <summary>ClearScrollback while scrolled back re-anchors the view on the live screen.</summary>
    [Fact]
    public void ClearScrollback_WhileScrolledBack_SnapsToBottom()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        transport.Emit(Encoding.UTF8.GetBytes(string.Concat(Enumerable.Range(1, 60).Select(i => $"line {i}\r\n"))));
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.ScrollLines(-10); // view history
            Assert.True(BufferOf(bridge).YDisp < BufferOf(bridge).YBase);
        }

        bridge.ClearScrollback();

        lock (bridge.AcquireLock())
        {
            var buffer = BufferOf(bridge);
            Assert.Equal(0, buffer.YDisp);
            Assert.Equal(0, buffer.YBase);
            Assert.Contains("line 60", buffer.Lines[^2].TranslateToString(true).ToString()); // last row = blank cursor row
        }
    }

    /// <summary>ClearScrollback on an empty/short buffer is a no-op (no dirty repaint).</summary>
    [Fact]
    public void ClearScrollback_NoHistory_NoOp()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        transport.Emit("hello"u8.ToArray());
        bridge.ConsumeDirty();
        bridge.ClearScrollback();

        Assert.False(bridge.ConsumeDirty());
    }
}
