using System;

namespace XtermSharp.Net;

/// <summary>
/// Semantic prompt/command markers recorded from <c>OSC 133</c> shell integration
/// sequences on normal-buffer lines.
/// </summary>
/// <remarks>
/// Markers are a bitmask because several can land on the same line (a prompt start
/// and a command start commonly share a line). <c>OSC 133;A</c> = <see cref="PromptStart"/>,
/// <c>B</c> = <see cref="CommandStart"/>, <c>C</c> = <see cref="OutputStart"/>,
/// <c>D</c> = <see cref="CommandEnd"/>.
/// </remarks>
[Flags]
public enum ShellIntegrationMarker
{
    /// <summary>No marker.</summary>
    None = 0,

    /// <summary>Prompt start (<c>OSC 133;A</c>).</summary>
    PromptStart = 1,

    /// <summary>Command start - the user input begins (<c>OSC 133;B</c>).</summary>
    CommandStart = 2,

    /// <summary>Output start - the command was executed (<c>OSC 133;C</c>).</summary>
    OutputStart = 4,

    /// <summary>Command end, with an exit code when reported (<c>OSC 133;D[;exit]</c>).</summary>
    CommandEnd = 8
}
