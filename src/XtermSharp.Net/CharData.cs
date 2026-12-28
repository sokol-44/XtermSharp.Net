#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;
using System.Diagnostics;

namespace XtermSharp.Net
{
    /// <summary>
    /// MIGUEL TODO:
    /// The original code used Rune + Code, but it really makes no sense to keep those separate, excpt for null that has a
    /// zero-width thing for code 0.
    /// </summary>
    [DebuggerDisplay("[CharData (Attr={Attribute},Rune={Rune},W={Width},Code={Code})]")]
    internal struct CharData
    {
        public long Attribute;
        public Rune Rune;
        public int Width;
        public int Code;

        // ((long)flags << 18) | (fg << 9) | bg | (underlineStyle << 32) | (underlineColor << 35);
        // The low 32 bits are the legacy layout (see BufferCell.Attribute); underline
        // style/color live above them so existing consumers of the int portion are stable.

        public const long DefaultAttr =
            (long)Renderer.DefaultColor << 9 | (256 << 0)
            | ((long)CharacterAttribute.DefaultUnderlineColor << CharacterAttribute.UnderlineColorShift);
        public const long InvertedAttr =
            (long)Renderer.InvertedDefaultColor << 9 | (256 << 0) | Renderer.InvertedDefaultColor
            | ((long)CharacterAttribute.DefaultUnderlineColor << CharacterAttribute.UnderlineColorShift);

        public static CharData Null = new CharData(DefaultAttr, '\u0200', 1, 0);
        public static CharData WhiteSpace = new CharData(DefaultAttr, ' ', 1, 32);
        public static CharData LeftBrace = new CharData(DefaultAttr, '{', 1, 123);
        public static CharData RightBrace = new CharData(DefaultAttr, '}', 1, 125);
        public static CharData LeftBracket = new CharData(DefaultAttr, '[', 1, 91);
        public static CharData RightBracket = new CharData(DefaultAttr, ']', 1, 93);
        public static CharData LeftParenthesis = new CharData(DefaultAttr, '(', 1, 40);
        public static CharData RightParenthesis = new CharData(DefaultAttr, ')', 1, 41);
        public static CharData Period = new CharData(DefaultAttr, '.', 1, 46);

        public CharData(long attribute, Rune rune, int width, int code)
        {
            Attribute = attribute;
            Rune = rune;
            Width = width;
            Code = code;
        }

        /// <summary>
        /// Returns an empty CharData with the specified attribute
        /// </summary>
        /// <param name="attribute"></param>
        public CharData(long attribute)
        {
            Attribute = attribute;
            Rune = '\u0200';
            Width = 1;
            Code = 0;
        }

        /// <summary>
        /// Returns true if this CharData matches the given Rune, irrespective of character attributes
        /// </summary>
        public bool MatchesRune(Rune rune)
        {
            return rune == Rune;
        }

        /// <summary>
        /// Returns true if this CharData matches the given Rune, irrespective of character attributes
        /// </summary>
        public bool MatchesRune(CharData chr)
        {
            return Rune == chr.Rune;
        }

        /// <summary>
        /// returns true if this CharData matches Null or has a code of 0
        /// </summary>
        public bool IsNullChar()
        {
            return Rune == Null.Rune || Code == 0;
        }
    }
}
