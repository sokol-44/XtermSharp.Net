#nullable enable
using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace XtermSharp.Net.WinForms.Input;

/// <summary>
/// IMM32 IME message handler owned by the WinForms terminal control. Reads
/// committed UTF-16 text from <c>GCS_RESULTSTR</c>, positions the OS composition
/// window at the terminal cursor, and keeps Windows' native composition UI working
/// while the committed text flows into the terminal input path.
/// </summary>
/// <remarks>
/// The inline preedit overlay is deferred (documented follow-up): this MVP keeps
/// the OS composition window and delivers only committed text.
/// </remarks>
internal sealed class WinFormsImeHandler
{
    private const int WmImeStartComposition = 0x010D;
    private const int WmImeEndComposition = 0x010E;
    private const int WmImeComposition = 0x010F;
    private const int WmImeChar = 0x0286;

    private const uint GcsCompStr = 0x0008;
    private const uint GcsResultStr = 0x0800;

    private const uint CfsPoint = 0x0002;
    private const uint CfsForcePosition = 0x0020;

    private readonly Control _owner;
    private readonly Action<string> _onCommit;
    private readonly Func<(int X, int Y)> _getCaretClientPixelPos;

    /// <summary>
    /// Creates the handler for <paramref name="owner"/>.
    /// </summary>
    /// <param name="owner">Control whose HWND receives the IME messages.</param>
    /// <param name="onCommit">Callback receiving each committed text string.</param>
    /// <param name="getCaretClientPixelPos">Returns the caret position in client physical pixels.</param>
    public WinFormsImeHandler(
        Control owner,
        Action<string> onCommit,
        Func<(int X, int Y)> getCaretClientPixelPos)
    {
        _owner = owner;
        _onCommit = onCommit;
        _getCaretClientPixelPos = getCaretClientPixelPos;
    }

    /// <summary>
    /// Processes one IME-related window message.
    /// </summary>
    /// <param name="m">Window message.</param>
    /// <returns><c>true</c> when the message was fully handled and must not reach DefWindowProc.</returns>
    public bool TryProcessMessage(ref Message m)
    {
        switch (m.Msg)
        {
            case WmImeStartComposition:
                UpdateCompositionPosition();
                return false;

            case WmImeComposition:
                return ProcessComposition(ref m);

            case WmImeEndComposition:
                return false;

            case WmImeChar:
                // Committed text already comes from GCS_RESULTSTR; swallow the
                // fallback WM_IME_CHAR so Windows cannot re-deliver it as WM_CHAR.
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// Moves the OS composition window to the terminal cursor cell so candidate
    /// windows follow the caret instead of appearing at the control origin.
    /// </summary>
    public void UpdateCompositionPosition()
    {
        if (!_owner.IsHandleCreated)
        {
            return;
        }

        var hImc = ImmGetContext(_owner.Handle);
        if (hImc == 0)
        {
            return;
        }

        try
        {
            var (x, y) = _getCaretClientPixelPos();
            var form = new CompositionForm
            {
                Style = CfsPoint | CfsForcePosition,
                CurrentPos = new Point { X = x, Y = y }
            };
            _ = ImmSetCompositionWindow(hImc, ref form);
        }
        finally
        {
            _ = ImmReleaseContext(_owner.Handle, hImc);
        }
    }

    private bool ProcessComposition(ref Message m)
    {
        var flags = m.LParam;
        var hasResult = (flags & GcsResultStr) != 0;
        var hasComp = (flags & GcsCompStr) != 0;
        if (!hasResult)
        {
            return false;
        }

        var hImc = ImmGetContext(_owner.Handle);
        if (hImc != 0)
        {
            try
            {
                var committed = ReadCompositionString(hImc, GcsResultStr);
                if (!string.IsNullOrEmpty(committed))
                {
                    _onCommit(committed);
                }
            }
            finally
            {
                _ = ImmReleaseContext(_owner.Handle, hImc);
            }
        }

        // No composition update accompanies the commit: returning without
        // DefWindowProc prevents Windows from synthesizing duplicate WM_CHARs.
        if (!hasComp)
        {
            return true;
        }

        // Keep the composition window updating, but hide the result flag so
        // DefWindowProc does not echo the committed string a second time.
        m.LParam = flags & ~(nint)GcsResultStr;
        return false;
    }

    private static string? ReadCompositionString(nint hImc, uint index)
    {
        var byteLength = ImmGetCompositionStringW(hImc, index, null, 0);
        if (byteLength <= 0)
        {
            return null;
        }

        var buffer = ArrayPool<byte>.Shared.Rent(byteLength);
        try
        {
            var bytesRead = ImmGetCompositionStringW(hImc, index, buffer, (uint)byteLength);
            return ImeResultParser.DecodeUtf16(buffer, bytesRead);
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Point
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CompositionForm
    {
        public uint Style;
        public Point CurrentPos;
        public Rect Area;
    }

    [DllImport("imm32.dll", ExactSpelling = true)]
    private static extern nint ImmGetContext(nint hWnd);

    [DllImport("imm32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ImmReleaseContext(nint hWnd, nint hImc);

    [DllImport("imm32.dll", ExactSpelling = true)]
    private static extern int ImmGetCompositionStringW(nint hImc, uint dwIndex, byte[]? lpBuf, uint dwBufLen);

    [DllImport("imm32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ImmSetCompositionWindow(nint hImc, ref CompositionForm lpCompForm);
}
