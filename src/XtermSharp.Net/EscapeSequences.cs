#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;
namespace XtermSharp.Net
{
    /// <summary>
    /// Common terminal input escape/control byte sequences used by keyboard mapping and terminal I/O.
    /// </summary>
    internal static class EscapeSequences
    {
        /// <summary>Line feed (LF) sequence.</summary>
        public static byte[] CmdNewline = { 10 };
        /// <summary>Carriage return (CR) sequence.</summary>
        public static byte[] CmdRet = { 13 };
        /// <summary>Escape (ESC) sequence.</summary>
        public static byte[] CmdEsc = { 0x1b };
        /// <summary>Delete (DEL) sequence.</summary>
        public static byte[] CmdDel = { 0x7f };
        /// <summary>Delete-key CSI sequence.</summary>
        public static byte[] CmdDelKey = { 0x1b, (byte)'[', (byte)'3', (byte)'~' };
        /// <summary>Application-cursor up sequence.</summary>
        public static byte[] MoveUpApp = { 0x1b, (byte)'O', (byte)'A' };
        /// <summary>Normal-cursor up sequence.</summary>
        public static byte[] MoveUpNormal = { 0x1b, (byte)'[', (byte)'A' };
        /// <summary>Application-cursor down sequence.</summary>
        public static byte[] MoveDownApp = { 0x1b, (byte)'O', (byte)'B' };
        /// <summary>Normal-cursor down sequence.</summary>
        public static byte[] MoveDownNormal = { 0x1b, (byte)'[', (byte)'B' };
        /// <summary>Application-cursor left sequence.</summary>
        public static byte[] MoveLeftApp = { 0x1b, (byte)'O', (byte)'D' };
        /// <summary>Normal-cursor left sequence.</summary>
        public static byte[] MoveLeftNormal = { 0x1b, (byte)'[', (byte)'D' };
        /// <summary>Application-cursor right sequence.</summary>
        public static byte[] MoveRightApp = { 0x1b, (byte)'O', (byte)'C' };
        /// <summary>Normal-cursor right sequence.</summary>
        public static byte[] MoveRightNormal = { 0x1b, (byte)'[', (byte)'C' };
        /// <summary>Application-cursor home sequence.</summary>
        public static byte[] MoveHomeApp = { 0x1b, (byte)'O', (byte)'H' };
        /// <summary>Normal-cursor home sequence.</summary>
        public static byte[] MoveHomeNormal = { 0x1b, (byte)'[', (byte)'H' };
        /// <summary>Application-cursor end sequence.</summary>
        public static byte[] MoveEndApp = { 0x1b, (byte)'O', (byte)'F' };
        /// <summary>Normal-cursor end sequence.</summary>
        public static byte[] MoveEndNormal = { 0x1b, (byte)'[', (byte)'F' };
        /// <summary>Tab sequence.</summary>
        public static byte[] CmdTab = { 9 };
        /// <summary>Back-tab sequence.</summary>
        public static byte[] CmdBackTab = { 0x1b, (byte)'[', (byte)'Z' };
        /// <summary>Page-up sequence.</summary>
        public static byte[] CmdPageUp = { 0x1b, (byte)'[', (byte)'5', (byte)'~' };
        /// <summary>Page-down sequence.</summary>
        public static byte[] CmdPageDown = { 0x1b, (byte)'[', (byte)'6', (byte)'~' };

        /// <summary>Function-key sequences (F1-F12).</summary>
        public static byte[][] CmdF = {
            new byte [] { 0x1b, (byte) 'O', (byte) 'P' }, /* F1 */
            new byte [] { 0x1b, (byte) 'O', (byte) 'Q' }, /* F2 */
            new byte [] { 0x1b, (byte) 'O', (byte) 'R' }, /* F3 */
            new byte [] { 0x1b, (byte) 'O', (byte) 'S' }, /* F4 */
            new byte [] { 0x1b, (byte) '[', (byte) '1', (byte) '5', (byte) '~' }, /* F5 */
            new byte [] { 0x1b, (byte) '[', (byte) '1', (byte) '7', (byte) '~' }, /* F6 */
            new byte [] { 0x1b, (byte) '[', (byte) '1', (byte) '8', (byte) '~' }, /* F7 */
            new byte [] { 0x1b, (byte) '[', (byte) '1', (byte) '9', (byte) '~' }, /* F8 */
            new byte [] { 0x1b, (byte) '[', (byte) '2', (byte) '0', (byte) '~' }, /* F9 */
            new byte [] { 0x1b, (byte) '[', (byte) '2', (byte) '1', (byte) '~' }, /* F10 */
            new byte [] { 0x1b, (byte) '[', (byte) '2', (byte) '3', (byte) '~' }, /* F11 */
            new byte [] { 0x1b, (byte) '[', (byte) '2', (byte) '4', (byte) '~' }, /* F12 */
        };
    }
}
