// ECMA-48/xterm underline style names (Single, Double) are the standard terms; CA1720
// would rename them around CLR type names, which hurts compatibility terminology.
#pragma warning disable CA1720

namespace XtermSharp.Net;

/// <summary>
/// Underline style selected by <c>SGR 4:x</c>.
/// </summary>
/// <remarks>
/// Values follow the xterm/ECMA-48 mapping: <c>4:0</c> off, <c>4:1</c> single,
/// <c>4:2</c> double, <c>4:3</c> curly, <c>4:4</c> dotted, <c>4:5</c> dashed.
/// <c>SGR 21</c> is reported as <see cref="Double"/>; a bare <c>SGR 4</c> as <see cref="Single"/>.
/// </remarks>
public enum UnderlineStyle
{
    /// <summary>No underline.</summary>
    None = 0,

    /// <summary>Single underline (<c>SGR 4</c> / <c>4:1</c>).</summary>
    Single = 1,

    /// <summary>Double underline (<c>SGR 21</c> / <c>4:2</c>).</summary>
    Double = 2,

    /// <summary>Curly underline (<c>SGR 4:3</c>).</summary>
    Curly = 3,

    /// <summary>Dotted underline (<c>SGR 4:4</c>).</summary>
    Dotted = 4,

    /// <summary>Dashed underline (<c>SGR 4:5</c>).</summary>
    Dashed = 5
}
