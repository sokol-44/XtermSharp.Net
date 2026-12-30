using System;
using System.Drawing;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// STA/message-loop test harness and clipboard stability helpers for WinForms
/// controls. WinForms controls and the Windows clipboard require an STA thread;
/// xUnit worker threads are MTA, so every control test runs inside this runner.
/// </summary>
internal static class WinFormsTestHelper
{
    /// <summary>Runs a test body on a dedicated STA thread, propagating exceptions.</summary>
    /// <param name="action">Test body.</param>
    public static void RunSta(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        ExceptionDispatchInfo? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ExceptionDispatchInfo.Capture(ex);
            }
        })
        {
            IsBackground = true,
            Name = "WinFormsTest STA"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60)))
        {
            Assert.Fail("STA test thread did not finish within 60 seconds.");
        }

        failure?.Throw();
    }

    /// <summary>
    /// Runs a test body on an STA thread with a real <see cref="TerminalControl"/>
    /// hosted on an off-screen form. The control handle exists before the body runs,
    /// so resize/DPI/font initialization has already happened.
    /// </summary>
    /// <param name="bridge">Bridge bound to the control.</param>
    /// <param name="action">Test body receiving the control.</param>
    /// <param name="width">Control width in pixels.</param>
    /// <param name="height">Control height in pixels.</param>
    /// <param name="fontFamily">Optional font family override.</param>
    /// <param name="show">Kept for call-site clarity; the form is always shown off-screen
    /// so the control receives a real visible handle (WinForms only creates handles for visible controls).</param>
    public static void WithControl(
        TerminalBridge bridge,
        Action<TerminalControl> action,
        int width = 640,
        int height = 240,
        string? fontFamily = null,
        bool show = true)
    {
        ArgumentNullException.ThrowIfNull(bridge);
        ArgumentNullException.ThrowIfNull(action);
        _ = show;
        RunSta(() =>
        {
            using var form = new Form
            {
                ShowInTaskbar = false,
                FormBorderStyle = FormBorderStyle.None,
                StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000),
                AutoSize = false,
            };
            var control = new TerminalControl(bridge);
            if (fontFamily is not null)
            {
                control.FontFamily = fontFamily;
            }

            control.Size = new Size(width, height);
            form.Controls.Add(control);
            form.Show();
            Application.DoEvents();
            try
            {
                action(control);
            }
            finally
            {
                control.Dispose();
                if (form.Visible)
                {
                    form.Close();
                }
            }
        });
    }

    /// <summary>Runs an isolated clipboard test body on an STA thread and clears the clipboard afterwards.</summary>
    /// <param name="action">Test body.</param>
    public static void RunClipboard(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        RunSta(() =>
        {
            try
            {
                action();
            }
            finally
            {
                TryClearClipboard();
            }
        });
    }

    /// <summary>Places text on the Windows clipboard, retrying transiently locked states and verifying readback.</summary>
    /// <param name="text">Text to place.</param>
    public static void SetClipboardText(string text)
    {
        var last = default(Exception);
        for (var attempt = 0; attempt < 40; attempt++)
        {
            try
            {
                Clipboard.SetDataObject(text, copy: true, retryTimes: 5, retryDelay: 20);
                if (Clipboard.ContainsText(TextDataFormat.UnicodeText) &&
                    Clipboard.GetText(TextDataFormat.UnicodeText) == text)
                {
                    return;
                }
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
            {
                last = ex;
            }

            Application.DoEvents();
            Thread.Sleep(25);
        }

        Assert.Fail($"Could not set the clipboard after retries: {last}");
    }

    /// <summary>Reads text from the Windows clipboard, retrying transiently locked states.</summary>
    /// <returns>Clipboard text or null when empty/unavailable.</returns>
    public static string? TryGetClipboardText()
    {
        var last = default(Exception);
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                return Clipboard.ContainsText(TextDataFormat.UnicodeText)
                    ? Clipboard.GetText(TextDataFormat.UnicodeText)
                    : null;
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
            {
                last = ex;
                Application.DoEvents();
                Thread.Sleep(25);
            }
        }

        Assert.Fail($"Could not read the clipboard after retries: {last}");
        return null;
    }

    /// <summary>Clears the clipboard if possible; used for test isolation.</summary>
    public static void TryClearClipboard()
    {
        for (var attempt = 0; attempt < 20; attempt++)
        {
            try
            {
                Clipboard.Clear();
                if (!Clipboard.ContainsText(TextDataFormat.UnicodeText))
                {
                    return;
                }
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.ExternalException or InvalidOperationException)
            {
                // Clipboard transiently locked: retry.
            }

            Application.DoEvents();
            Thread.Sleep(25);
        }
    }
}
