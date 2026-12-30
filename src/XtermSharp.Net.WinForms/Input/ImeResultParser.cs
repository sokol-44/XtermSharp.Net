#nullable enable
using System.Text;

namespace XtermSharp.Net.WinForms.Input;

/// <summary>
/// Pure decoding helpers for IMM32 composition-string buffers (UTF-16 byte counts).
/// </summary>
internal static class ImeResultParser
{
    /// <summary>
    /// Decodes a UTF-16LE IMM32 composition buffer. Non-positive or out-of-range
    /// lengths and odd trailing bytes are rejected/trimmed because IMM32 reports
    /// byte counts (and negative error codes) even for Unicode strings.
    /// </summary>
    /// <param name="buffer">Buffer filled by <c>ImmGetCompositionStringW</c>.</param>
    /// <param name="byteCount">Byte count returned by the API.</param>
    /// <returns>Decoded text, or null when there is no data.</returns>
    public static string? DecodeUtf16(byte[]? buffer, int byteCount)
    {
        if (buffer is null || byteCount <= 0 || byteCount > buffer.Length)
        {
            return null;
        }

        var wholeCodeUnits = byteCount & ~1;
        if (wholeCodeUnits == 0)
        {
            return null;
        }

        return Encoding.Unicode.GetString(buffer, 0, wholeCodeUnits);
    }
}
