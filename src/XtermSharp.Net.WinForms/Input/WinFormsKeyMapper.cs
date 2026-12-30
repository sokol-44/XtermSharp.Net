#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace XtermSharp.Net.WinForms.Input;

/// <summary>
/// Translates WinForms key events into VT100/Xterm byte sequences. Pure static
/// mapper with no UI or terminal dependency beyond the DECCKM/DECKPAM/LNM flags,
/// so every sequence is unit-testable without a window handle.
/// </summary>
/// <remarks>
/// Printable characters are not mapped here: <c>WM_CHAR</c> delivers them after
/// <c>TranslateMessage</c> (including AltGr and dead-key composed text). Clipboard
/// shortcuts (Ctrl+Shift+C/V) are intercepted by the control, not mapped here.
/// </remarks>
public static class WinFormsKeyMapper
{
    /// <summary>F5..F12 tilde codes; 16 and 22 are unassigned by xterm.</summary>
    private static readonly int[] F5PlusCodes = [15, 17, 18, 19, 20, 21, 23, 24];

    /// <summary>
    /// True when the right Alt key is held (Windows AltGr layouts deliver
    /// Ctrl+Alt for characters such as <c>ą</c>, <c>€</c> or <c>@</c>).
    /// </summary>
    public static bool IsAltGrActive() => (GetKeyState(VkRMenu) & 0x8000) != 0;

    /// <summary>
    /// True for Alt+key combinations that the control should intercept before
    /// WinForms menu/mnemonic processing and map to an ESC-prefixed Meta sequence.
    /// </summary>
    /// <param name="keyData">WinForms key plus modifiers.</param>
    /// <returns><c>true</c> when the key is a Meta/menu candidate.</returns>
    public static bool IsMetaCandidate(Keys keyData)
    {
        var alt = (keyData & Keys.Alt) != 0;
        var ctrl = (keyData & Keys.Control) != 0;
        if (!alt || ctrl || IsAltGrActive())
        {
            return false;
        }

        var key = keyData & Keys.KeyCode;
        return key is (>= Keys.A and <= Keys.Z) or (>= Keys.D0 and <= Keys.D9)
            or Keys.Back or Keys.Enter or Keys.Space or Keys.Tab or Keys.Escape;
    }

    /// <summary>
    /// Maps a key press to its VT sequence, or null when the key produces no
    /// terminal input (printable keys arrive through <c>WM_CHAR</c>).
    /// </summary>
    /// <param name="keyData">WinForms key plus modifier flags.</param>
    /// <param name="applicationCursorKeys">DECCKM (CSI ?1h): arrows/Home/End use SS3 instead of CSI.</param>
    /// <param name="applicationKeypad">DECKPAM (ESC =): numeric keypad sends SS3 sequences.</param>
    /// <param name="newLineMode">LNM (CSI 20h): Enter sends CRLF instead of CR.</param>
    /// <param name="altSendsEscape">When true, Alt prefixes ESC (Meta/ESC convention).</param>
    /// <returns>VT/UTF-8 bytes to send, or null when nothing should be sent.</returns>
    public static byte[]? MapKey(
        Keys keyData,
        bool applicationCursorKeys,
        bool applicationKeypad = false,
        bool newLineMode = false,
        bool altSendsEscape = true)
    {
        var key = keyData & Keys.KeyCode;
        var shift = (keyData & Keys.Shift) != 0;
        var ctrl = (keyData & Keys.Control) != 0;
        var alt = (keyData & Keys.Alt) != 0;

        // AltGr surfaces as Ctrl+Alt: let TranslateMessage deliver the composed
        // layout character through WM_CHAR instead of treating it as Meta.
        if (alt && (ctrl || IsAltGrActive()))
        {
            return null;
        }

        // xterm modifier parameter bias: encoded as 1 + (shift=1 | alt=2 | ctrl=4).
        var modifier = (shift ? 1 : 0) | (alt ? 2 : 0) | (ctrl ? 4 : 0);

        if (TryCursorKey(key, modifier, applicationCursorKeys, out var cursorBytes))
        {
            return cursorBytes;
        }

        if (TryTildeKey(key, modifier, out var tildeBytes))
        {
            return tildeBytes;
        }

        if (TryFunctionKey(key, modifier, out var functionBytes))
        {
            return functionBytes;
        }

        if (applicationKeypad && TryKeypadKey(key, out var keypadBytes))
        {
            return keypadBytes;
        }

        switch (key)
        {
            case Keys.Escape:
                return alt && altSendsEscape ? [0x1B, 0x1B] : [0x1B];
            case Keys.Tab:
                if (shift && !ctrl && !alt)
                {
                    return Esc("[Z");
                }
                return alt && altSendsEscape ? [0x1B, (byte)'\t'] : [(byte)'\t'];
            case Keys.Enter:
                if (alt && altSendsEscape)
                {
                    return [0x1B, (byte)'\r'];
                }
                return newLineMode ? [(byte)'\r', (byte)'\n'] : [(byte)'\r'];
            case Keys.Back:
                if (alt && altSendsEscape)
                {
                    return [0x1B, 0x7F];
                }
                return ctrl ? [0x08] : [0x7F];
        }

        if (ctrl)
        {
            if (key is >= Keys.A and <= Keys.Z)
            {
                return [(byte)(key - Keys.A + 1)];
            }

            return key switch
            {
                Keys.Space or Keys.D2 => [0x00],
                Keys.OemOpenBrackets => [0x1B],
                Keys.OemPipe or Keys.OemBackslash => [0x1C],
                Keys.OemCloseBrackets => [0x1D],
                Keys.D6 => [0x1E],
                Keys.OemMinus or Keys.OemQuestion => [0x1F],
                _ => null
            };
        }

        if (alt && altSendsEscape)
        {
            if (key is >= Keys.A and <= Keys.Z)
            {
                var ch = shift ? (char)key : char.ToLowerInvariant((char)key);
                return [0x1B, (byte)ch];
            }

            if (key is >= Keys.D0 and <= Keys.D9 && !shift)
            {
                return [0x1B, (byte)('0' + (key - Keys.D0))];
            }

            if (key == Keys.Space)
            {
                return [0x1B, (byte)' '];
            }
        }

        return null;
    }

    private static bool TryCursorKey(Keys key, int modifier, bool applicationCursorKeys, out byte[]? bytes)
    {
        char? final = key switch
        {
            Keys.Up => 'A',
            Keys.Down => 'B',
            Keys.Right => 'C',
            Keys.Left => 'D',
            Keys.Home => 'H',
            Keys.End => 'F',
            _ => null
        };

        if (final is not char cursorFinal)
        {
            bytes = null;
            return false;
        }

        bytes = modifier > 0
            ? Esc($"[1;{modifier + 1}{cursorFinal}")
            : applicationCursorKeys ? Esc($"O{cursorFinal}") : Esc($"[{cursorFinal}");
        return true;
    }

    private static bool TryTildeKey(Keys key, int modifier, out byte[]? bytes)
    {
        int? code = key switch
        {
            Keys.Insert => 2,
            Keys.Delete => 3,
            Keys.PageUp => 5,
            Keys.PageDown => 6,
            >= Keys.F5 and <= Keys.F12 => F5PlusCodes[key - Keys.F5],
            _ => null
        };

        if (code is not int tildeCode)
        {
            bytes = null;
            return false;
        }

        bytes = modifier > 0 ? Esc($"[{tildeCode};{modifier + 1}~") : Esc($"[{tildeCode}~");
        return true;
    }

    private static bool TryFunctionKey(Keys key, int modifier, out byte[]? bytes)
    {
        char? final = key switch
        {
            Keys.F1 => 'P',
            Keys.F2 => 'Q',
            Keys.F3 => 'R',
            Keys.F4 => 'S',
            _ => null
        };

        if (final is not char functionFinal)
        {
            bytes = null;
            return false;
        }

        bytes = modifier > 0 ? Esc($"[1;{modifier + 1}{functionFinal}") : Esc($"O{functionFinal}");
        return true;
    }

    private static bool TryKeypadKey(Keys key, out byte[]? bytes)
    {
        if (key is >= Keys.NumPad0 and <= Keys.NumPad9)
        {
            bytes = Esc($"O{(char)('p' + (key - Keys.NumPad0))}");
            return true;
        }

        char? final = key switch
        {
            Keys.Decimal => 'n',
            Keys.Divide => 'o',
            Keys.Multiply => 'j',
            Keys.Add => 'k',
            Keys.Subtract => 'm',
            _ => null
        };

        if (final is not char keypadFinal)
        {
            bytes = null;
            return false;
        }

        bytes = Esc($"O{keypadFinal}");
        return true;
    }

    /// <summary>ASCII helper: prefix ESC and encode the remainder as ASCII bytes.</summary>
    private static byte[] Esc(string suffix)
    {
        var bytes = new byte[suffix.Length + 1];
        bytes[0] = 0x1B;
        Encoding.ASCII.GetBytes(suffix, 0, suffix.Length, bytes, 1);
        return bytes;
    }

    private const int VkRMenu = 0xA5;

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetKeyState(int nVirtKey);
}
