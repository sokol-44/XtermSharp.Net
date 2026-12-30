using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// WinForms control input/routing smoke tests on a real STA handle: mapped key
/// messages, WM_CHAR/surrogate/IME committed text, focus reports, clipboard
/// shortcut interception and dirty-frame invalidation.
/// </summary>
public sealed class TerminalControlInputTests
{
    private const uint WmKeyDown = 0x0100;
    private const uint WmChar = 0x0102;
    private const uint WmGetDlgCode = 0x0087;
    private const uint DlgcWantArrows = 0x0001;
    private const uint DlgcWantTab = 0x0002;
    private const uint DlgcWantAllKeys = 0x0004;
    private const uint DlgcWantChars = 0x0080;

    private static void Feed(TerminalBridge bridge, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(bytes, bytes.Length);
        }
    }

    private static string LastSent(FakeTransport transport)
        => Encoding.UTF8.GetString(transport.Sent[^1]);

    private static bool ProcessCmdKey(TerminalControl control, Keys keyData)
    {
        var method = typeof(TerminalControl).GetMethod(
            "ProcessCmdKey",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("ProcessCmdKey not found");
        var msg = new Message { Msg = (int)WmKeyDown, HWnd = control.Handle, WParam = (nint)(keyData & Keys.KeyCode) };
        var args = new object?[] { msg, keyData };
        return (bool)method.Invoke(control, args)!;
    }

    private static void InvokePrivate(TerminalControl control, string name, params object?[] args)
    {
        var method = typeof(TerminalControl).GetMethod(
            name,
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"{name} not found");
        method.Invoke(control, args);
    }

    [DllImport("user32.dll", EntryPoint = "SendMessageW", ExactSpelling = true)]
    private static extern nint SendMessage(nint hWnd, uint msg, nint wParam, nint lParam);

    [Fact]
    public void WndProc_DialogCode_AcceptsArrowsTabAllKeysAndChars()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            var result = SendMessage(
                control.Handle,
                WmGetDlgCode,
                0,
                0);
            var expected = DlgcWantArrows | DlgcWantTab | DlgcWantAllKeys | DlgcWantChars;
            Assert.Equal((nint)expected, result);
        });
    }

    [Fact]
    public void KeyDown_MappedKey_SendsVtSequence()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            SendMessage(control.Handle, WmKeyDown, (nint)Keys.Up, 0);
            Assert.Equal("\x1b[A", LastSent(transport));

            Feed(bridge, "\x1b[?1h"); // DECCKM application cursor mode
            SendMessage(control.Handle, WmKeyDown, (nint)Keys.Up, 0);
            Assert.Equal("\x1bOA", LastSent(transport));
        });
    }

    [Fact]
    public void KeyDown_PrintableKey_DoesNotSendFromKeyDown()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            SendMessage(control.Handle, WmKeyDown, (nint)Keys.A, 0);
            Assert.Empty(transport.Sent);
        });
    }

    [Fact]
    public void WMChar_SendsUtf8TextAndCombinesSurrogatePairs()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            SendMessage(control.Handle, WmChar, 'A', 0);
            Assert.Equal("A", LastSent(transport));

            var count = transport.Sent.Count;
            SendMessage(control.Handle, WmChar, 0x01, 0); // control char already emitted by key mapper
            Assert.Equal(count, transport.Sent.Count);

            SendMessage(control.Handle, WmChar, 0xD83D, 0);
            Assert.Equal(count, transport.Sent.Count); // high surrogate is latched
            SendMessage(control.Handle, WmChar, 0xDE00, 0);
            Assert.Equal("\U0001F600", LastSent(transport));

            count = transport.Sent.Count;
            SendMessage(control.Handle, WmChar, 0xDE00, 0); // unpaired low surrogate dropped
            Assert.Equal(count, transport.Sent.Count);
        });
    }

    [Fact]
    public void ImeCommit_SendsUtf8AndClearsPendingSurrogate()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            SendMessage(control.Handle, WmChar, 0xD83D, 0);
            InvokePrivate(control, "CommitImeText", "中文");
            Assert.Equal("中文", LastSent(transport));

            var count = transport.Sent.Count;
            SendMessage(control.Handle, WmChar, 0xDE00, 0);
            Assert.Equal(count, transport.Sent.Count);
        });
    }

    [Fact]
    public void FocusEvents_SendFocusReportsWhenModeEnabled()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            Feed(bridge, "\x1b[?1004h"); // DECSET 1004 focus reporting
            InvokePrivate(control, "OnGotFocus", EventArgs.Empty);
            Assert.Equal("\x1b[I", LastSent(transport));

            InvokePrivate(control, "OnLostFocus", EventArgs.Empty);
            Assert.Equal("\x1b[O", LastSent(transport));
        });
    }

    [Fact]
    public void FocusLoss_ClearsPendingHighSurrogate()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            SendMessage(control.Handle, WmChar, 0xD83D, 0);
            InvokePrivate(control, "OnLostFocus", EventArgs.Empty);
            var count = transport.Sent.Count;
            SendMessage(control.Handle, WmChar, 0xDE00, 0);
            Assert.Equal(count, transport.Sent.Count);
        });
    }

    [Fact]
    public void ClipboardShortcuts_AreInterceptedBeforeTerminalInput()
    {
        using var bridge = new TerminalBridge();
        var transport = new FakeTransport();
        bridge.Attach(transport);

        WinFormsTestHelper.WithControl(bridge, control =>
        {
            bridge.ConsumeDirty();

            Assert.True(ProcessCmdKey(control, Keys.Control | Keys.Shift | Keys.C));
            Assert.Empty(transport.Sent);

            Assert.True(ProcessCmdKey(control, Keys.Control | Keys.Insert));
            Assert.Empty(transport.Sent);

            Assert.True(ProcessCmdKey(control, Keys.Control | Keys.Shift | Keys.A));
            Assert.True(bridge.ConsumeDirty());
            Assert.Empty(transport.Sent);
        });
    }

    [Fact]
    public void FrameTick_InvalidatesOnlyWhenDirty()
    {
        using var bridge = new TerminalBridge();
        WinFormsTestHelper.WithControl(bridge, control =>
        {
            bridge.ConsumeDirty();
            var invalidated = 0;
            control.Invalidated += (_, _) => invalidated++;

            InvokePrivate(control, "OnFrameTick", null, EventArgs.Empty);
            Assert.Equal(0, invalidated);

            bridge.MarkDirty();
            InvokePrivate(control, "OnFrameTick", null, EventArgs.Empty);
            Assert.Equal(1, invalidated);

            InvokePrivate(control, "OnFrameTick", null, EventArgs.Empty);
            Assert.Equal(1, invalidated);
        });
    }
}
