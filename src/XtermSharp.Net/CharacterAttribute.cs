#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;

namespace XtermSharp.Net
{
    // TODO: rename to CharacterAttributes or similar
    [Flags]
    internal enum FLAGS
    {
        BOLD = 1,
        UNDERLINE = 2,
        BLINK = 4,
        INVERSE = 8,
        INVISIBLE = 16,
        DIM = 32,
        ITALIC = 64,
        CrossedOut = 128
    }

    internal static class CharacterAttribute
    {
        /// <summary>
        /// Extended attribute layout (long): the low 32 bits are the legacy layout
        /// ((flags &lt;&lt; 18) | (fg &lt;&lt; 9) | bg, plus the protected bit at 26), the
        /// underline style/color live above them.
        /// </summary>
        public const int UnderlineStyleShift = 32;
        public const int UnderlineColorShift = 35;

        public const long UnderlineStyleMask = 0x7L << UnderlineStyleShift;
        public const long UnderlineColorMask = 0x1ffL << UnderlineColorShift;

        /// <summary>Palette index meaning "no explicit underline color" (renderer default).</summary>
        public const int DefaultUnderlineColor = 0x1ff;

        public static UnderlineStyle GetUnderlineStyle(long attribute) =>
            (UnderlineStyle)((attribute >> UnderlineStyleShift) & 0x7);

        public static int GetUnderlineColorIndex(long attribute) =>
            (int)((attribute >> UnderlineColorShift) & 0x1ff);

        public static long WithUnderlineStyle(long attribute, UnderlineStyle style) =>
            (attribute & ~UnderlineStyleMask) | ((long)style << UnderlineStyleShift);

        public static long WithUnderlineColorIndex(long attribute, int colorIndex) =>
            (attribute & ~UnderlineColorMask) | ((long)(colorIndex & 0x1ff) << UnderlineColorShift);

        /// <summary>
        /// Temporary, longer term in Attribute we will add a proper encoding
        /// </summary>
        /// <param name="attribute"></param>
        /// <returns></returns>
        public static string ToSGR(long attribute)
        {
            var result = "0";

            var ca = (FLAGS)((attribute >> 18) & 0xff);
            if (ca.HasFlag(FLAGS.BOLD))
            {
                result += ";1";
            }
            if (ca.HasFlag(FLAGS.UNDERLINE))
            {
                var style = GetUnderlineStyle(attribute);
                result += style == UnderlineStyle.None || style == UnderlineStyle.Single
                    ? ";4"
                    : $";4:{(int)style}";
            }
            if (ca.HasFlag(FLAGS.BLINK))
            {
                result += ";5";
            }
            if (ca.HasFlag(FLAGS.INVERSE))
            {
                result += ";7";
            }
            if (ca.HasFlag(FLAGS.INVISIBLE))
            {
                result += ";8";
            }

            int fg = (int)((attribute >> 9) & 0x1ff);

            if (fg != Renderer.DefaultColor)
            {
                if (fg > 16)
                {
                    result += $";38;5;{fg}";
                }
                else
                {
                    if (fg >= 8)
                    {
                        result += $";{9}{fg - 8};";
                    }
                    else
                    {
                        result += $";{3}{fg};";
                    }
                }
            }

            int bg = (int)(attribute & 0x1ff);
            if (bg != Renderer.DefaultColor)
            {
                if (bg > 16)
                {
                    result += $";48;5;{bg}";
                }
                else
                {
                    if (bg >= 8)
                    {
                        result += $";{10}{bg - 8};";
                    }
                    else
                    {
                        result += $";{4}{bg};";
                    }
                }
            }

            var underlineColor = GetUnderlineColorIndex(attribute);
            if (underlineColor != DefaultUnderlineColor)
            {
                result += $";58;5;{underlineColor}";
            }

            result += "m";
            return result;
        }

    }
}
