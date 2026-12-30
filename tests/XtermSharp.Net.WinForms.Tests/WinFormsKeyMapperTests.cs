using System.Text;
using System.Windows.Forms;
using XtermSharp.Net.WinForms.Input;

namespace XtermSharp.Net.WinForms.Tests;

/// <summary>
/// Pure WinForms key mapper tests: VT sequences, modifiers, DECCKM/DECKPAM,
/// LNM, Ctrl control bytes and Alt/AltGr handling (no window handle required).
/// </summary>
public sealed class WinFormsKeyMapperTests
{
    private static string? Map(
        Keys keyData,
        bool appCursor = false,
        bool appKeypad = false,
        bool newLineMode = false)
    {
        var bytes = WinFormsKeyMapper.MapKey(keyData, appCursor, appKeypad, newLineMode);
        return bytes is null ? null : Encoding.ASCII.GetString(bytes);
    }

    [Theory]
    [InlineData(Keys.Up, "\x1b[A")]
    [InlineData(Keys.Down, "\x1b[B")]
    [InlineData(Keys.Right, "\x1b[C")]
    [InlineData(Keys.Left, "\x1b[D")]
    [InlineData(Keys.Home, "\x1b[H")]
    [InlineData(Keys.End, "\x1b[F")]
    public void CursorKeys_NormalMode(Keys key, string expected)
        => Assert.Equal(expected, Map(key));

    [Theory]
    [InlineData(Keys.Up, "\x1bOA")]
    [InlineData(Keys.Down, "\x1bOB")]
    [InlineData(Keys.Right, "\x1bOC")]
    [InlineData(Keys.Left, "\x1bOD")]
    [InlineData(Keys.Home, "\x1bOH")]
    [InlineData(Keys.End, "\x1bOF")]
    public void CursorKeys_ApplicationMode(Keys key, string expected)
        => Assert.Equal(expected, Map(key, appCursor: true));

    [Theory]
    [InlineData(Keys.Up, "\x1b[1;5A")]
    [InlineData(Keys.Down, "\x1b[1;5B")]
    [InlineData(Keys.Right, "\x1b[1;5C")]
    [InlineData(Keys.Left, "\x1b[1;5D")]
    [InlineData(Keys.Home, "\x1b[1;5H")]
    [InlineData(Keys.End, "\x1b[1;5F")]
    public void CursorKeys_Ctrl(Keys key, string expected)
    {
        Assert.Equal(expected, Map(key | Keys.Control));
        Assert.Equal(expected, Map(key | Keys.Control, appCursor: true));
    }

    [Theory]
    [InlineData(Keys.Insert, "\x1b[2~", "\x1b[2;5~")]
    [InlineData(Keys.Delete, "\x1b[3~", "\x1b[3;5~")]
    [InlineData(Keys.PageUp, "\x1b[5~", "\x1b[5;5~")]
    [InlineData(Keys.PageDown, "\x1b[6~", "\x1b[6;5~")]
    public void TildeKeys(Keys key, string normal, string ctrl)
    {
        Assert.Equal(normal, Map(key));
        Assert.Equal(ctrl, Map(key | Keys.Control));
    }

    [Fact]
    public void EditingKeys()
    {
        Assert.Equal("\x7f", Map(Keys.Back));
        Assert.Equal("\x08", Map(Keys.Back | Keys.Control));
        Assert.Equal("\t", Map(Keys.Tab));
        Assert.Equal("\x1b[Z", Map(Keys.Tab | Keys.Shift));
        Assert.Equal("\r", Map(Keys.Enter));
        Assert.Equal("\r\n", Map(Keys.Enter, newLineMode: true));
        Assert.Equal("\x1b", Map(Keys.Escape));
    }

    [Theory]
    [InlineData(Keys.F1, "\x1bOP", "\x1b[1;5P")]
    [InlineData(Keys.F2, "\x1bOQ", "\x1b[1;5Q")]
    [InlineData(Keys.F3, "\x1bOR", "\x1b[1;5R")]
    [InlineData(Keys.F4, "\x1bOS", "\x1b[1;5S")]
    public void FunctionKeys_F1ToF4(Keys key, string normal, string ctrl)
    {
        Assert.Equal(normal, Map(key));
        Assert.Equal(ctrl, Map(key | Keys.Control));
    }

    [Theory]
    [InlineData(Keys.F5, "\x1b[15~")]
    [InlineData(Keys.F6, "\x1b[17~")]
    [InlineData(Keys.F7, "\x1b[18~")]
    [InlineData(Keys.F8, "\x1b[19~")]
    [InlineData(Keys.F9, "\x1b[20~")]
    [InlineData(Keys.F10, "\x1b[21~")]
    [InlineData(Keys.F11, "\x1b[23~")]
    [InlineData(Keys.F12, "\x1b[24~")]
    public void FunctionKeys_F5ToF12(Keys key, string expected)
        => Assert.Equal(expected, Map(key));

    [Fact]
    public void FunctionKey_F5_Ctrl()
        => Assert.Equal("\x1b[15;5~", Map(Keys.F5 | Keys.Control));

    [Theory]
    [InlineData(Keys.A, 0x01)]
    [InlineData(Keys.C, 0x03)]
    [InlineData(Keys.D, 0x04)]
    [InlineData(Keys.L, 0x0C)]
    [InlineData(Keys.Z, 0x1A)]
    public void CtrlLetters(Keys key, int expected)
    {
        var bytes = WinFormsKeyMapper.MapKey(key | Keys.Control, false);
        Assert.NotNull(bytes);
        Assert.Equal(new[] { (byte)expected }, bytes);
    }

    [Fact]
    public void CtrlPunctuation()
    {
        Assert.Equal("\x00", Map(Keys.Space | Keys.Control));
        Assert.Equal("\x00", Map(Keys.D2 | Keys.Control));
        Assert.Equal("\x1b", Map(Keys.OemOpenBrackets | Keys.Control));
        Assert.Equal("\x1c", Map(Keys.OemPipe | Keys.Control));
        Assert.Equal("\x1d", Map(Keys.OemCloseBrackets | Keys.Control));
        Assert.Equal("\x1e", Map(Keys.D6 | Keys.Control));
        Assert.Equal("\x1f", Map(Keys.OemMinus | Keys.Control));
    }

    [Fact]
    public void AltArrow_UsesModifierParameter()
    {
        Assert.Equal("\x1b[1;3A", Map(Keys.Up | Keys.Alt));
        Assert.Equal("\x1b[1;2A", Map(Keys.Up | Keys.Shift));
        Assert.Equal("\x1b[1;4A", Map(Keys.Up | Keys.Shift | Keys.Alt));
        Assert.Equal("\x1b[1;5A", Map(Keys.Up | Keys.Control));
        Assert.Equal("\x1b[1;6A", Map(Keys.Up | Keys.Shift | Keys.Control));
    }

    [Fact]
    public void ApplicationKeypad_Digits()
    {
        Assert.Equal("\x1bOp", Map(Keys.NumPad0, appKeypad: true));
        Assert.Equal("\x1bOy", Map(Keys.NumPad9, appKeypad: true));
        Assert.Null(Map(Keys.NumPad0));
    }

    [Fact]
    public void ApplicationKeypad_Operators()
    {
        Assert.Equal("\x1bOn", Map(Keys.Decimal, appKeypad: true));
        Assert.Equal("\x1bOo", Map(Keys.Divide, appKeypad: true));
        Assert.Equal("\x1bOj", Map(Keys.Multiply, appKeypad: true));
        Assert.Equal("\x1bOk", Map(Keys.Add, appKeypad: true));
        Assert.Equal("\x1bOm", Map(Keys.Subtract, appKeypad: true));
    }

    [Fact]
    public void AltPrefixesEscForLettersDigitsAndSpace()
    {
        Assert.Equal("\u001bb", Map(Keys.B | Keys.Alt));
        Assert.Equal("\u001bB", Map(Keys.B | Keys.Alt | Keys.Shift));
        Assert.Equal("\u001b3", Map(Keys.D3 | Keys.Alt));
        Assert.Equal("\u001b ", Map(Keys.Space | Keys.Alt));
        Assert.Equal("\x1b\r", Map(Keys.Enter | Keys.Alt));
        Assert.Equal("\x1b\t", Map(Keys.Tab | Keys.Alt));
        Assert.Equal("\x1b\x7f", Map(Keys.Back | Keys.Alt));
        Assert.Equal("\x1b\x1b", Map(Keys.Escape | Keys.Alt));
    }

    [Fact]
    public void AltPrefixesDigitsButNotShiftedDigits()
    {
        Assert.Equal("\u001b3", Map(Keys.D3 | Keys.Alt));
        Assert.Null(WinFormsKeyMapper.MapKey(Keys.D3 | Keys.Alt | Keys.Shift, false));
    }

    [Fact]
    public void AltGr_CtrlAlt_NotMapped()
    {
        Assert.Null(WinFormsKeyMapper.MapKey(Keys.A | Keys.Control | Keys.Alt, false));
        Assert.Null(WinFormsKeyMapper.MapKey(Keys.E | Keys.Control | Keys.Alt, false));
    }

    [Fact]
    public void MetaCandidate_ExcludesCtrlAndAltGrCombos()
    {
        Assert.True(WinFormsKeyMapper.IsMetaCandidate(Keys.B | Keys.Alt));
        Assert.True(WinFormsKeyMapper.IsMetaCandidate(Keys.D3 | Keys.Alt));
        Assert.True(WinFormsKeyMapper.IsMetaCandidate(Keys.Enter | Keys.Alt));
        Assert.True(WinFormsKeyMapper.IsMetaCandidate(Keys.Back | Keys.Alt));
        Assert.False(WinFormsKeyMapper.IsMetaCandidate(Keys.B | Keys.Control | Keys.Alt));
        Assert.False(WinFormsKeyMapper.IsMetaCandidate(Keys.B));
        Assert.False(WinFormsKeyMapper.IsMetaCandidate(Keys.F1 | Keys.Alt));
    }

    [Fact]
    public void PrintableKeys_NotMapped()
    {
        Assert.Null(WinFormsKeyMapper.MapKey(Keys.A, false));
        Assert.Null(WinFormsKeyMapper.MapKey(Keys.D1, false));
    }

    [Fact]
    public void AltSendsEscapeDisabled_DoesNotPrefixEsc()
    {
        Assert.Null(WinFormsKeyMapper.MapKey(Keys.B | Keys.Alt, false, altSendsEscape: false));
        Assert.Equal("\x1b", WinFormsKeyMapper.MapKey(Keys.Escape | Keys.Alt, false, altSendsEscape: false)
            is { } bytes ? Encoding.ASCII.GetString(bytes) : null);
    }
}
