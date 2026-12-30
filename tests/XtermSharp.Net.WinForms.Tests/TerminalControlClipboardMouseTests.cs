using System;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// WinForms clipboard (paste/copy/select-all) and mouse (wheel/selection/auto-copy/
/// right-click paste/remote reporting) tests on a real STA control handle.
/// </summary>
public sealed class TerminalControlClipboardMouseTests
{
    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    private static void WithClipboardControl(
        TerminalBridge bridge,
        string? clipboardText,
        Action<TerminalControl> action,
        int width = 640,
        int height = 240)
    {
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            try
            {
                if (clipboardText is null)
                {
                    WinFormsTestHelper.TryClearClipboard();
                }
                else
                {
                    WinFormsTestHelper.SetClipboardText(clipboardText);
                }

                action(control);
            }
            finally
            {
                WinFormsTestHelper.TryClearClipboard();
            }
        }, width, height);
    }

    private static void InvokeMouse(TerminalControl control, string method, MouseEventArgs args)
    {
        var info = typeof(TerminalControl).GetMethod(
            method,
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"{method} not found");
        info.Invoke(control, [args]);
    }

    private static MouseEventArgs Mouse(MouseButtons button, int clicks, int x, int y, int delta = 0)
        => new(button, clicks, x, y, delta);

    [Fact]
    public void Paste_BracketedMode_DelimitersPlacedCorrectly()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Feed(bridge, "\x1b[?2004h");

        WithClipboardControl(bridge, "pasted", control =>
        {
            control.Paste();

            Assert.Equal(
                "\x1b[200~pasted\x1b[201~",
                Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        });
    }

    [Fact]
    public void Paste_StripsEmbeddedBracketedPasteTerminator()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Feed(bridge, "\x1b[?2004h");

        WithClipboardControl(bridge, "a\x1b[201~b", control =>
        {
            control.Paste();

            Assert.Equal(
                "\x1b[200~ab\x1b[201~",
                Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        });
    }

    [Fact]
    public void Paste_NormalizesLineEndings()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WithClipboardControl(bridge, "a\r\nb\nc", control =>
        {
            control.Paste();

            Assert.Equal("a\rb\rc", Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        });
    }

    [Fact]
    public void Paste_EmptyClipboard_NoSend()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WithClipboardControl(bridge, "", control =>
        {
            control.Paste();

            Assert.Empty(transport.Sent);
        });
    }

    [Fact]
    public void Paste_HugePayload_DeliveredIntact()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        var payload = new string('p', 128 * 1024);

        WithClipboardControl(bridge, payload, control =>
        {
            control.Paste();

            Assert.Equal(payload, Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        });
    }

    [Fact]
    public void Copy_NoSelection_LeavesClipboardUntouched()
    {
        using var bridge = new TerminalBridge();
        WithClipboardControl(bridge, "sentinel", control =>
        {
            control.CopySelection();

            Assert.Equal("sentinel", WinFormsTestHelper.TryGetClipboardText());
        });
    }

    [Fact]
    public void SelectAll_ThenCopySelection_WritesTextToClipboard()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "hello world");

        WithClipboardControl(bridge, "", control =>
        {
            control.SelectAll();
            control.CopySelection();

            Assert.Contains("hello world", WinFormsTestHelper.TryGetClipboardText() ?? string.Empty);
        });
    }

    [Fact]
    public void Wheel_WithoutMouseReporting_ScrollsScrollback()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, string.Concat(Enumerable.Range(1, 60).Select(i => $"line {i}\r\n")));

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            int yDispBefore;
            lock (bridge.AcquireLock())
            {
                var buffer = (XtermSharp.Net.Buffer)bridge.Terminal.Buffer;
                yDispBefore = buffer.YDisp;
                Assert.True(yDispBefore > 0);
            }

            bridge.ConsumeDirty();
            InvokeMouse(control, "OnMouseWheel", Mouse(MouseButtons.None, 0, 10, 10, 120));

            lock (bridge.AcquireLock())
            {
                var buffer = (XtermSharp.Net.Buffer)bridge.Terminal.Buffer;
                Assert.Equal(yDispBefore - 3, buffer.YDisp);
            }

            Assert.True(bridge.ConsumeDirty());
        });
    }

    [Fact]
    public void Wheel_WithMouseReporting_SendsButton4And5()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Feed(bridge, "\x1b[?1000h\x1b[?1006h");

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            var (cw, ch) = control.CellMetrics;
            var x = (int)(2 * cw + 1);
            var y = (int)(3 * ch + 1);

            InvokeMouse(control, "OnMouseWheel", Mouse(MouseButtons.None, 0, x, y, 120));
            Assert.Equal("\x1b[<64;3;4M", Encoding.UTF8.GetString(transport.Sent[^1]));

            InvokeMouse(control, "OnMouseWheel", Mouse(MouseButtons.None, 0, x, y, -120));
            Assert.Equal("\x1b[<65;3;4M", Encoding.UTF8.GetString(transport.Sent[^1]));
        });
    }

    [Fact]
    public void MouseReporting_ClickSendsPressAndRelease()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Feed(bridge, "\x1b[?1000h\x1b[?1006h");

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            var (cw, ch) = control.CellMetrics;
            var x = (int)(2 * cw + 1);
            var y = (int)(ch + 1);

            InvokeMouse(control, "OnMouseDown", Mouse(MouseButtons.Left, 1, x, y));
            Assert.Equal("\x1b[<0;3;2M", Encoding.UTF8.GetString(transport.Sent[^1]));

            InvokeMouse(control, "OnMouseUp", Mouse(MouseButtons.Left, 1, x, y));
            Assert.Equal("\x1b[<0;3;2m", Encoding.UTF8.GetString(transport.Sent[^1]));
        });
    }

    [Fact]
    public void LeftDrag_SelectsAndReleaseAutoCopies()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "hello world");

        WithClipboardControl(bridge, "", control =>
        {
            var (cw, ch) = control.CellMetrics;
            var y = (int)(ch / 2);
            var startX = 1;
            var endX = (int)(5 * cw + 1);

            InvokeMouse(control, "OnMouseDown", Mouse(MouseButtons.Left, 1, startX, y));
            InvokeMouse(control, "OnMouseMove", Mouse(MouseButtons.Left, 0, endX, y));
            InvokeMouse(control, "OnMouseUp", Mouse(MouseButtons.Left, 1, endX, y));

            Assert.Equal("hello", WinFormsTestHelper.TryGetClipboardText());
        });
    }

    [Fact]
    public void DoubleClick_SelectsWord()
    {
        using var bridge = new TerminalBridge();
        Feed(bridge, "echo hello world");

        WithClipboardControl(bridge, "", control =>
        {
            var (cw, ch) = control.CellMetrics;
            var x = (int)(7 * cw + 1);
            var y = (int)(ch / 2);

            InvokeMouse(control, "OnMouseDown", Mouse(MouseButtons.Left, 2, x, y));
            control.CopySelection();

            Assert.Equal("hello", WinFormsTestHelper.TryGetClipboardText());
        });
    }

    [Fact]
    public void RightClick_WithoutSelection_DoesNotPaste()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WithClipboardControl(bridge, "pasted", control =>
        {
            InvokeMouse(control, "OnMouseDown", Mouse(MouseButtons.Right, 1, 5, 5));

            Assert.Empty(transport.Sent);
        });
    }

    [Fact]
    public void RightClick_WithSelection_PastesClipboard()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);
        Feed(bridge, "hello world");

        WithClipboardControl(bridge, "", control =>
        {
            var (cw, ch) = control.CellMetrics;
            var y = (int)(ch / 2);

            // Drag-select first so the selection is active (auto-copy writes "hello").
            InvokeMouse(control, "OnMouseDown", Mouse(MouseButtons.Left, 1, 1, y));
            InvokeMouse(control, "OnMouseMove", Mouse(MouseButtons.Left, 0, (int)(5 * cw + 1), y));
            InvokeMouse(control, "OnMouseUp", Mouse(MouseButtons.Left, 1, (int)(5 * cw + 1), y));

            WinFormsTestHelper.SetClipboardText("PASTE");
            InvokeMouse(control, "OnMouseDown", Mouse(MouseButtons.Right, 1, 5, y));

            Assert.Equal("PASTE", Encoding.UTF8.GetString(Assert.Single(transport.Sent)));
        });
    }
}
