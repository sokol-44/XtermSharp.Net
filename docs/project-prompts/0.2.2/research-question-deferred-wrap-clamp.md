# Deep research question: XtermSharp.Net deferred-wrap (pending wrap) vs fuzz-hardening cursor clamp breaks xterm conformance

## Audience / context
You are helping debug a .NET terminal emulator engine named **XtermSharp.Net** (C#), a vendored/ported xterm.js-style terminal core. The target reader knows nothing about this project. This document is self-contained.

## What this project is
- C# engine in `src/XtermSharp.Net/`.
- `Terminal` exposes `Wraparound` (DECAWM autowrap, default true), `MarginMode`, `Cols`, `Rows`, buffer state.
- `Buffer` holds cursor `X`, `Y`, `YBase`, lines (`BufferLine`), margins.
- `InputHandler.Print(data, start, end)` writes printable chars into the active buffer row. It uses a simple cursor model: after writing a char at the last column it increments `X` to `cols` (one past last column). The next printable char sees `X > right` and performs wrap (if wraparound mode) before writing. There is no separate "wrapPending" boolean.
- There is xterm.js conformance test suite imported as fixtures (76 cases passing on clean code) in `tests/XtermSharp.Net.Tests/Conformance/XtermEscapeSequenceTests.cs` (feeds `.in` bytes, compares screen to `.text`).

## The problem
A 0.1.7 fuzz-hardening edit clamps cursor X before printing to avoid out-of-bounds writes after DECCOLM shrink / stale cursor. That clamp is too aggressive and breaks **deferred wrap / pending wrap**.

### Symptom (reproduced)
For a 10-col terminal:
```csharp
var h = new TerminalHarness(new TerminalOptions { Cols = 10, Rows = 5 });
h.Feed("ABCDEFGHIJ12345"); // 15 chars
// expected: row0="ABCDEFGHIJ", row1="12345"
// actual (current code): row0="ABCDEFGHI5", row1="" , cursor=(10,0)
```
And across separate feed calls:
```csharp
h.Feed("ABCDEFGHIJ"); // cursor becomes (10,0) pending wrap
h.Feed("K");
// expected: row0="ABCDEFGHIJ", row1="K"
// actual: row0="ABCDEFGHIK", row1=""  (K overwrote last col)
```
The 10th char is written at col 9 and X becomes 10 (pending wrap). The next char should wrap to next line. Instead X gets clamped back to 9 and the char overwrites col 9.

## Root-cause locations (confirmed)
Two clamps cause this:

### Clamp A (start of Print)
```csharp
// CsSshClient vendor edit (0.1.7 fuzz finding crash-1423cf8f):
// hostile CSI can park X past the row (DECCOLM shrink) OR negative;
// clamp before printing. Also re-clamp per glyph below when the
// effective right margin is narrower than the line (stale MarginRight).
if (buffer.X < 0) buffer.X = 0;
if (buffer.X >= bufferRow.Length && bufferRow.Length > 0)
    buffer.X = bufferRow.Length - 1;
```
When X==bufferRow.Length (legitimate pending wrap, e.g. 10 for a 10-col row), this clamps to 9.

### Clamp B (inside print loop, before wrap check)
```csharp
var right = terminal.MarginMode ? buffer.MarginRight : cols - 1;
// ... (clamp right to row length)
if (buffer.X > right)
    buffer.X = right;
```
Also clamps pending-wrap X (right+1) back to right.

## What was tried
I changed Clamp A to:
```csharp
if (buffer.X > bufferRow.Length && bufferRow.Length > 0)
    buffer.X = bufferRow.Length;
```
and Clamp B to:
```csharp
if (buffer.X > right + 1)
    buffer.X = right + 1;
```
This fixed the two pending-wrap repro tests above.

### But it broke existing xterm conformance fixtures
Running `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug -f net10.0`:
- clean code: 76 passed, 0 failed (plus 5 skipped unrelated reflow tests)
- with this fix: 76 passed, 2 failed

Failures:
1. `XtermSharp.Net.Tests.Conformance.XtermEscapeSequenceTests.EscapeSequence_MatchesXterm(name: "t0006-IND")`
   - Strings differ around pos 59: expected shows `7` at a position, actual shows `8` shifted by 1 column (off-by-one to the right).
2. `XtermSharp.Net.Tests.Conformance.XtermEscapeSequenceTests.EscapeSequence_MatchesXterm(name: "t0056-ED")`
   - Expected empty string, actual `"     !"`.
These are imported xterm.js conformance fixtures (`t0006-IND.in/.text`, `t0056-ED.in/.text`) from `tests/XtermSharp.Net.Tests/Fixtures/XtermEscapeSequences/`.
The fix was reverted because it regressed conformance.

## Relevant code context
### Print() wrap/write path (excerpt)
```csharp
var wrapAroundMode = terminal.Wraparound;
...
var right = terminal.MarginMode ? buffer.MarginRight : cols - 1;
if (right > bufferRow.Length - 1) right = bufferRow.Length - 1;
// stale cursor clamp (Clamp B) currently:
if (buffer.X > right) buffer.X = right;

if (buffer.X + chWidth - 1 > right)
{
    // autowrap - DECAWM
    if (wrapAroundMode)
    {
        buffer.X = terminal.MarginMode ? buffer.MarginLeft : 0;

        if (buffer.Y >= buffer.ScrollBottom)
        {
            terminal.Scroll(isWrapped: true);
        }
        else
        {
            buffer.Lines[++buffer.Y].IsWrapped = true;
        }

        bufferRow = buffer.Lines[buffer.Y + buffer.YBase];
    }
    else
    {
        if (chWidth == 2) { continue; } // FIXME
        buffer.X = right;
    }
}

// final write guard
if (buffer.X + chWidth > bufferRow.Length) { continue; }

... insert mode / set cell ...
bufferRow[buffer.X++] = charData;
// wide char spacer loop increments X too
```

Start-of-Print clamp (Clamp A) is before this loop, after resolving bufferRow.

## What is needed from research
1. What is the correct xterm.js / VT model for deferred wrap (DECAWM) state: is it represented as cursor column == cols (one past right margin) or as a boolean pending-wrap flag? How does xterm.js represent it internally (`_isWrapped`/`wraparoundMode`/cursor position)?
2. Given this C# implementation models pending wrap as `X == right+1` (no separate flag), what is the correct, conformance-safe way to keep stale-cursor OOB protection without breaking pending wrap?
3. Why would allowing `X == bufferRow.Length` / `X == right+1` break `t0006-IND` and `t0056-ED` xterm conformance cases? What edge cases do IND (ESC D) and ED (CSI Ps J) have when cursor is in pending-wrap column?
4. Propose a minimal fix that:
   - preserves deferred wrap across Feed() calls,
   - keeps the 0.1.7 fuzz hardening (no OOB write / no exception from hostile CSI/resize),
   - passes xterm conformance fixtures including `t0006-IND` and `t0056-ED`,
   - is safe for DECCOLM/margin shrink stale-cursor scenarios.
5. Suggest exact regression tests (including the two pending-wrap tests and any IND/ED pending-wrap cases) for this codebase style.

## Constraints
- Must not regress existing 76 passing conformance fixtures.
- Must not reintroduce fuzz OOB crashes (hostile CSI can park X far past row, negative, or desync after DECCOLM/margin shrink).
- Minimal change preferred; no parser redesign.
