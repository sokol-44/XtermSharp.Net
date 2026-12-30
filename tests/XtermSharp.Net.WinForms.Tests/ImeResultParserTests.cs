using System.Text;
using XtermSharp.Net.WinForms.Input;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// IMM32 composition-string buffer decoding tests: byte-count semantics, error
/// returns, surrogate pairs and multi-code-unit CJK text.
/// </summary>
public sealed class ImeResultParserTests
{
    private static byte[] Utf16(string text) => Encoding.Unicode.GetBytes(text);

    [Fact]
    public void DecodeUtf16_DecodesAscii()
    {
        var bytes = Utf16("abc");
        Assert.Equal("abc", ImeResultParser.DecodeUtf16(bytes, bytes.Length));
    }

    [Fact]
    public void DecodeUtf16_DecodesCjkAndSurrogatePairs()
    {
        var bytes = Utf16("中文😀");
        Assert.Equal("中文😀", ImeResultParser.DecodeUtf16(bytes, bytes.Length));
    }

    [Fact]
    public void DecodeUtf16_ZeroOrNegativeLength_ReturnsNull()
    {
        var bytes = Utf16("a");
        Assert.Null(ImeResultParser.DecodeUtf16(bytes, 0));
        Assert.Null(ImeResultParser.DecodeUtf16(bytes, -1));
        Assert.Null(ImeResultParser.DecodeUtf16(bytes, -8));
    }

    [Fact]
    public void DecodeUtf16_OutOfRangeOrNullBuffer_ReturnsNull()
    {
        Assert.Null(ImeResultParser.DecodeUtf16(null, 4));
        var bytes = Utf16("a");
        Assert.Null(ImeResultParser.DecodeUtf16(bytes, bytes.Length + 2));
    }

    [Fact]
    public void DecodeUtf16_OddTrailingByte_IsIgnored()
    {
        var bytes = Utf16("ab");
        Assert.Equal("a", ImeResultParser.DecodeUtf16(bytes, bytes.Length - 1));
        Assert.Null(ImeResultParser.DecodeUtf16(bytes, 1));
    }

    [Fact]
    public void DecodeUtf16_EmptyBuffer_ReturnsNull()
    {
        Assert.Null(ImeResultParser.DecodeUtf16([], 0));
        Assert.Null(ImeResultParser.DecodeUtf16([], 2));
    }
}
