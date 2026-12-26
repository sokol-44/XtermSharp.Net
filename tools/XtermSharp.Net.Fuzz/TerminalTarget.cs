using System;
using System.Collections.Generic;

namespace XtermSharp.Net.Fuzz;

/// <summary>
/// Fuzz target: the headless VT/xterm engine fed with hostile remote output.
/// </summary>
/// <remarks>
/// <para>
/// This is the library equivalent of the parent server's
/// <c>tools/CsSshClient.Fuzz/Targets/TerminalTarget.cs</c>, minus the network and
/// UI layers: a fresh 80x25 <see cref="Terminal"/> per input, chunked feeding so
/// sequence boundaries are exercised, then grid invariants and a DSR recovery
/// probe. Any violation of the invariant contract throws
/// <see cref="FuzzAssertionException"/>, which libFuzzer records as a crash
/// artifact and the reproducer replays verbatim.
/// </para>
/// <para>
/// Contract: no exception may escape the parser for arbitrary bytes. The only
/// exception the target itself raises is <see cref="FuzzAssertionException"/>.
/// </para>
/// </remarks>
internal static class TerminalTarget
{
    /// <summary>Upper bound for one synthetic read chunk (matches production slice budgets).</summary>
    private const int MaxSliceLength = 512;

    /// <summary>Engine minimum columns (see <see cref="TerminalOptions.Cols"/>).</summary>
    private const int MinCols = 2;

    /// <summary>Engine minimum rows (see <see cref="TerminalOptions.Rows"/>).</summary>
    private const int MinRows = 1;

    /// <summary>Runs one input through a fresh terminal engine.</summary>
    /// <param name="data">Hostile byte stream; any content is legal.</param>
    public static void Run(ReadOnlySpan<byte> data)
    {
        var target = new RecordingDelegate();
        var terminal = new Terminal(target, new TerminalOptions());

        FeedInSlices(terminal, data);
        AssertGridInvariants(terminal);
        AssertParserRecovers(terminal, target);
        ExerciseOscAndResetPaths(terminal, target);
    }

    /// <summary>
    /// Feeds the input in slices derived from the input itself (1..512 bytes), which
    /// keeps a minimized reproducer's packet splitting stable.
    /// </summary>
    private static void FeedInSlices(Terminal terminal, ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty)
        {
            return;
        }

        var bytes = data.ToArray();
        var offset = 0;
        var index = 0;
        while (offset < bytes.Length)
        {
            // Deterministic slicing: the size comes from a rotating byte of the input.
            var sliceLength = Math.Min(1 + (bytes[index++ % bytes.Length] % MaxSliceLength), bytes.Length - offset);
            var slice = bytes.AsSpan(offset, sliceLength).ToArray();
            terminal.Feed(slice, slice.Length);
            offset += sliceLength;
        }
    }

    /// <summary>
    /// Asserts cursor/grid/scrollback bookkeeping invariants after the hostile stream.
    /// </summary>
    /// <remarks>
    /// Resize/reflow is deliberately NOT exercised here: a narrow-resize reflow of hostile
    /// content crashes <c>ReflowNarrower</c> (IndexOutOfRange) in the vendored engine. That is
    /// a pre-existing 0.1.x defect outside the extraction scope, recorded with a minimized
    /// reproducer in the parent repo (<c>docs/todo/XtermSharp.Net/todo-reflow-resize-crash.md</c>).
    /// Add the resize step back once the reflow guards land.
    /// </remarks>
    private static void AssertGridInvariants(Terminal terminal)
    {
        var buffer = terminal.Buffer;
        if (buffer.Cols < MinCols || buffer.Rows < MinRows)
        {
            throw new FuzzAssertionException(
                $"buffer geometry below engine minimum: cols={buffer.Cols} rows={buffer.Rows}");
        }

        if (buffer.CursorX < 0 || buffer.CursorX > buffer.Cols)
        {
            throw new FuzzAssertionException(
                $"cursor X out of range: X={buffer.CursorX} cols={buffer.Cols}");
        }

        if (buffer.CursorY < 0 || buffer.CursorY >= buffer.Rows)
        {
            throw new FuzzAssertionException(
                $"cursor Y out of range: Y={buffer.CursorY} rows={buffer.Rows}");
        }

        if (buffer.ScrollbackCount < 0)
        {
            throw new FuzzAssertionException($"negative scrollback: {buffer.ScrollbackCount}");
        }

        if (buffer.ViewportY < 0 || buffer.ViewportY > buffer.ScrollbackCount)
        {
            throw new FuzzAssertionException(
                $"viewport out of range: ViewportY={buffer.ViewportY} scrollback={buffer.ScrollbackCount}");
        }

        // Every visible row must resolve to a live line object (a null line means the
        // row bookkeeping and the line list desynced, which would crash a renderer).
        for (var row = 0; row < buffer.Rows; row++)
        {
            var line = buffer.GetLine(buffer.ViewportY + row);
            if (line == null)
            {
                throw new FuzzAssertionException(
                    $"null buffer line at absolute row {buffer.ViewportY + row} (rows={buffer.Rows})");
            }
        }

        // Cell reads must stay in bounds for the extreme corners.
        buffer.GetCell(0, 0);
        buffer.GetCell(buffer.Cols - 1, buffer.Rows - 1);
    }

    /// <summary>
    /// Proves the parser state machine is not wedged: after any hostile stream a CAN
    /// reset followed by a DSR must produce exactly one well-formed CPR reply.
    /// </summary>
    private static void AssertParserRecovers(Terminal terminal, RecordingDelegate target)
    {
        // CAN first: aborts a pending sequence WITHOUT side effects. Feeding the DSR's
        // ESC straight into an unterminated DCS would legitimately unhook it and emit
        // an extra DECRQSS reply - a probe artifact, not a bug.
        terminal.Feed(new byte[] { 0x18 });
        target.Sent.Clear();

        var dsr = "\x1b[6n"u8.ToArray();
        terminal.Feed(dsr);

        if (target.Sent.Count != 1 || !IsCursorPositionReport(target.Sent[0]))
        {
            throw new FuzzAssertionException(
                $"parser did not recover: DSR replies={target.Sent.Count}" +
                (target.Sent.Count > 0 ? $" first=[{Convert.ToHexString(target.Sent[0])}]" : string.Empty));
        }
    }

    /// <summary>
    /// Exercises the vendor-side OSC/reset paths (clipboard gate, hyperlinks, palette
    /// overrides, RIS/DECSTR, answerback) that must neither throw nor bypass defaults.
    /// </summary>
    private static void ExerciseOscAndResetPaths(Terminal terminal, RecordingDelegate target)
    {
        // OSC 52 write is denied by default (PuTTY-style security gate): the event must
        // stay silent, otherwise a remote program could replace the host clipboard.
        var writeRaised = false;
        Action<Terminal, string> onWrite = (_, _) => writeRaised = true;
        terminal.ClipboardWrite += onWrite;
        terminal.Feed("\x1b]52;c;AAAA\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]52;p;AAAA\x1b\\"u8.ToArray());
        terminal.ClipboardWrite -= onWrite;
        if (writeRaised)
        {
            throw new FuzzAssertionException("OSC 52 write raised ClipboardWrite under the default deny gate");
        }

        // Hyperlink open/close, palette + special-color OSC, then full resets.
        terminal.Feed("\x1b]8;;http://example\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]8;;\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]4;1;rgb:ff/00/00\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]10;rgb:0000/0000/0000\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]11;rgb:ffff/ffff/ffff\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]12;rgb:ff/0000/0000\x1b\\"u8.ToArray());
        terminal.Feed("\x1b]104\x1b\\"u8.ToArray());
        terminal.Feed("\x1bc"u8.ToArray());
        terminal.Feed("\x1b[!p"u8.ToArray());

        // ENQ transmits the configured answerback exactly once, then the terminal is
        // quiet again (the string is set after RIS, which resets engine state).
        terminal.Answerback = "fuzz-answerback";
        target.Sent.Clear();
        terminal.Feed(new byte[] { 0x05 });
        if (target.Sent.Count != 1)
        {
            throw new FuzzAssertionException($"ENQ answerback did not round-trip: replies={target.Sent.Count}");
        }

        AssertGridInvariants(terminal);
    }

    /// <summary>True when the reply is a well-formed CSI row;col R report.</summary>
    private static bool IsCursorPositionReport(byte[] reply)
    {
        // ESC [ digits ; digits R - manual scan, no regex allocation.
        if (reply.Length < 6 || reply[0] != 0x1b || reply[1] != (byte)'[' || reply[^1] != (byte)'R')
        {
            return false;
        }

        var semicolons = 0;
        for (var index = 2; index < reply.Length - 1; index++)
        {
            if (reply[index] == (byte)';')
            {
                semicolons++;
            }
            else if (reply[index] is < (byte)'0' or > (byte)'9')
            {
                return false;
            }
        }

        return semicolons == 1;
    }

    /// <summary>
    /// Captures engine replies (DSR/DA/ENQ); recording is synchronous inside
    /// <see cref="Terminal.Feed(byte[], int)"/>, so no drain step is needed.
    /// </summary>
    private sealed class RecordingDelegate : TerminalDelegate
    {
        /// <summary>Replies sent by the engine, in order.</summary>
        public List<byte[]> Sent { get; } = new List<byte[]>();

        /// <inheritdoc/>
        public override void Send(byte[] data)
        {
            // Copy: the engine may reuse its buffer after the callback returns.
            Sent.Add((byte[])data.Clone());
        }
    }
}

/// <summary>
/// Invariant violation inside the fuzz target: thrown deliberately so libFuzzer
/// records the input as a crash artifact (SharpFuzz reports any uncaught exception).
/// Never caught by the target.
/// </summary>
internal sealed class FuzzAssertionException(string message) : Exception(message);
