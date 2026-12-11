# Deep research question: XtermSharp.Net ReflowNarrower corrupts content on width decrease (vendored xterm.js reflow port)

## Audience / context
You are helping debug a .NET terminal emulator engine named **XtermSharp.Net** (C#). The target AI/person reading this knows nothing about this project. This document is self-contained.

## What this project is
- XtermSharp.Net is a .NET port/vendor-evolution of the xterm.js terminal buffer/reflow model (original upstream: migueldeicaza/XtermSharp; local fork/vendor history in this repo). It is NOT a full xterm.js JS codebase; it is C#.
- Core engine lives in `src/XtermSharp.Net/`.
- Key classes: `Terminal` (owns `Buffers`, `Cols`, `Rows`), `Buffer` (`CircularList<BufferLine> Lines`, `YBase`, `YDisp`, `Y`, `X`, scrollback), `BufferLine` (`CharData[]` cells, `IsWrapped`, `GetTrimmedLength()`, `CopyCellsFrom()`, `ReplaceCells()`, `Resize()`), `CharData` (Attribute, Rune, Width, Code; `CharData.Null` = empty), `ReflowStrategy`/`ReflowNarrower`/`ReflowWider`.
- `Buffer.Resize(newCols, newRows)` expands columns first (if growing), adjusts rows/YBase/YDisp, then if reflow enabled does `Reflow(newCols,newRows)` and then shrinks line width if cols decreased, then updates cols/rows.
- `IsWrapped` meaning: a continuation line has `IsWrapped=true` (soft-wrapped from the line above). The head line of a wrapped group is not marked wrapped.
- `IsReflowEnabled => hasScrollback` (normal screen buffer).
- Tests use xUnit; harness feeds bytes via `Terminal.Feed(bytes, len)` and inspects viewport via `Buffer.GetLine(Buffer.ViewportY + row)` / `IBufferLine.TranslateToString(trimRight)`.

## The problem (real visual symptom)
When terminal width decreases (user resizes window narrower), previously soft-wrapped lines become fractured into orphan stubs/split words/CJK tails, and stale characters can remain in cleared cells. PuTTY baseline shows correct reflow; this engine shows corruption. This is tracked as visual-error issue #2.

## What was already fixed (safe, small)
In `ReflowNarrower.Reflow`, after copying reflowed content, we now clear the full tail of each affected line from `destLineLengths[i]` to `min(newCols, line.Length)` with `CharData.Null`. Previously only one cell (`destLineLengths[i]`) was cleared. This fixed the "clear one cell only" problem but did NOT fix content corruption.

Current code (tail-clear block):
```csharp
// Clear stale cells after the reflowed content. The copy above writes
// [0, destLineLengths[i]) for each line; any old content beyond that
// (including wide-char spacer remnants) must be erased to avoid stray
// glyph artifacts after width decrease (visual-errors #2).
for (int i = 0; i < wrappedLines.Count; i++)
{
    var line = wrappedLines[i];
    var limit = Math.Min(newCols, line.Length);
    for (int c = destLineLengths[i]; c < limit; c++)
    {
        line[c] = CharData.Null;
    }
}
```

## Failing repro (engine-level, no UI)
The following xUnit tests fail (currently skipped in repo as "0.2.2 #2: narrow reflow content corruption still under investigation"). They use a harness with default options except Cols/Rows/Scrollback.

### Test 1
```csharp
[Fact]
public void Narrow_RewrapsLongLineWithoutOrphanStubs()
{
    var h = Create(20, 5); // cols=20 rows=5 scrollback=100
    h.Feed("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123"); // 30 chars

    Assert.Equal("ABCDEFGHIJKLMNOPQRST", RowText(h, 0)); // passes before resize
    Assert.Equal("UVWXYZ0123", RowText(h, 1));            // passes before resize

    h.Terminal.Resize(10, 5);

    Assert.Equal("ABCDEFGHIJ", RowText(h, 0));
    Assert.Equal("KLMNOPQRST", RowText(h, 1));
    Assert.Equal("UVWXYZ0123", RowText(h, 2));
    Assert.Equal(string.Empty, RowText(h, 3));
}
```
Observed failure: after resize row 0 became `ABCDEFGHIJKLMNOPQRS3` (20 chars wide, corruption / wrong copy; includes stray `3` and wrong length/content) in one debug run; also NRE/structural issues seen depending on state. This indicates the narrow reflow produces corrupted buffer structure/content.

### Test 2
```csharp
[Fact]
public void Narrow_RejoinsWrappedLines_NoSplitWordFragments()
{
    var h = Create(39, 10);
    h.Feed("Lorem ipsum dolor sit amet, consectetur"); // 39 chars
    h.Feed(" adipisci elit, sed eiusmod");             // continuation

    var before = RowText(h, 0) + RowText(h, 1);
    Assert.Contains("consectetur adipisci", before);

    h.Terminal.Resize(20, 10);
    // rebuild logical text from wrapped rows
}
```
Observed failure: rebuilt text became `Lorem ipsum dolor sit amet, consectetu adipisci el...` (missing `r` in "consectetur", truncated/corrupted end) - content lost/mis-copied.

## Relevant code (current)
### Buffer.Resize (excerpt)
```csharp
public void Resize(int newCols, int newRows)
{
    var newMaxLength = getCorrectBufferLength(newRows);
    if (newMaxLength > lines.MaxLength) lines.MaxLength = newMaxLength;

    if (this.lines.Length > 0)
    {
        // Deal with columns increasing (reducing needs to happen after reflow)
        if (cols < newCols)
        {
            for (int i = 0; i < lines.MaxLength; i++) lines[i]?.Resize(newCols, CharData.Null);
        }

        // ... row add/remove, YBase/YDisp adjustments, clamp cursor ...

        if (IsReflowEnabled)
        {
            this.Reflow(newCols, newRows);

            // Trim the end of the line off if cols shrunk
            if (cols > newCols)
            {
                for (int i = 0; i < lines.MaxLength; i++) lines[i]?.Resize(newCols, CharData.Null);
            }
        }

        rows = newRows;
        cols = newCols;
        if (MarginRight > newCols - 1) MarginRight = newCols - 1;
        if (MarginLeft > MarginRight) MarginLeft = MarginRight;
    }
    ScrollBottom = newRows - 1;
}
```

### ReflowNarrower (full)
```csharp
class ReflowNarrower : ReflowStrategy
{
    public override void Reflow(int newCols, int newRows, int oldCols, int oldRows)
    {
        // Gather all BufferLines that need to be inserted into the Buffer here so that they can be
        // batched up and only committed once
        List<InsertionSet> toInsert = new List<InsertionSet>();
        int countToInsert = 0;

        // Go backwards as many lines may be trimmed and this will avoid considering them
        for (int y = Buffer.Lines.Length - 1; y >= 0; y--)
        {
            // Check whether this line is a problem or not, if not skip it
            BufferLine nextLine = Buffer.Lines[y];
            int lineLength = nextLine.GetTrimmedLength();
            if (!nextLine.IsWrapped && lineLength <= newCols)
            {
                continue;
            }

            // Gather wrapped lines and adjust y to be the starting line
            List<BufferLine> wrappedLines = new List<BufferLine>();
            wrappedLines.Add(nextLine);
            while (nextLine.IsWrapped && y > 0)
            {
                nextLine = Buffer.Lines[--y];
                wrappedLines.Insert(0, nextLine);
            }

            // If these lines contain the cursor don't touch them, the program will handle fixing up
            // wrapped lines with the cursor
            int absoluteY = Buffer.YBase + Buffer.Y;

            if (absoluteY >= y && absoluteY < y + wrappedLines.Count)
            {
                continue;
            }

            int lastLineLength = wrappedLines[wrappedLines.Count - 1].GetTrimmedLength();
            int[] destLineLengths = GetNewLineLengths(wrappedLines, oldCols, newCols);
            int linesToAdd = destLineLengths.Length - wrappedLines.Count;

            int trimmedLines;
            if (Buffer.YBase == 0 && Buffer.Y != Buffer.Lines.Length - 1)
            {
                // If the top section of the buffer is not yet filled
                trimmedLines = Math.Max(0, Buffer.Y - Buffer.Lines.MaxLength + linesToAdd);
            }
            else
            {
                trimmedLines = Math.Max(0, Buffer.Lines.Length - Buffer.Lines.MaxLength + linesToAdd);
            }

            // Add the new lines
            List<BufferLine> newLines = new List<BufferLine>();
            for (int i = 0; i < linesToAdd; i++)
            {
                BufferLine newLine = Buffer.GetBlankLine(CharData.DefaultAttr, true);
                newLines.Add(newLine);
            }

            if (newLines.Count > 0)
            {
                toInsert.Add(new InsertionSet
                {
                    Start = y + wrappedLines.Count + countToInsert,
                    Lines = newLines.ToArray()
                });

                countToInsert += newLines.Count;
            }

            newLines.ForEach(l => wrappedLines.Add(l));

            // Copy buffer data to new locations, this needs to happen backwards to do in-place
            int destLineIndex = destLineLengths.Length - 1; // Math.floor(cellsNeeded / newCols);
            int destCol = destLineLengths[destLineIndex]; // cellsNeeded % newCols;
            if (destCol == 0)
            {
                destLineIndex--;
                destCol = destLineLengths[destLineIndex];
            }

            int srcLineIndex = wrappedLines.Count - linesToAdd - 1;
            int srcCol = lastLineLength;
            while (srcLineIndex >= 0)
            {
                int cellsToCopy = Math.Min(srcCol, destCol);
                wrappedLines[destLineIndex].CopyCellsFrom(wrappedLines[srcLineIndex], srcCol - cellsToCopy, destCol - cellsToCopy, cellsToCopy);
                destCol -= cellsToCopy;
                if (destCol == 0)
                {
                    destLineIndex--;
                    if (destLineIndex >= 0)
                        destCol = destLineLengths[destLineIndex];
                }

                srcCol -= cellsToCopy;
                if (srcCol == 0)
                {
                    srcLineIndex--;
                    int wrappedLinesIndex = Math.Max(srcLineIndex, 0);
                    srcCol = GetWrappedLineTrimmedLength(wrappedLines, wrappedLinesIndex, oldCols);
                }
            }

            // Clear stale cells after the reflowed content. The copy above writes
            // [0, destLineLengths[i]) for each line; any old content beyond that
            // (including wide-char spacer remnants) must be erased to avoid stray
            // glyph artifacts after width decrease (visual-errors #2).
            for (int i = 0; i < wrappedLines.Count; i++)
            {
                var line = wrappedLines[i];
                var limit = Math.Min(newCols, line.Length);
                for (int c = destLineLengths[i]; c < limit; c++)
                {
                    line[c] = CharData.Null;
                }
            }

            // Adjust viewport as needed
            int viewportAdjustments = linesToAdd - trimmedLines;
            while (viewportAdjustments-- > 0)
            {
                if (Buffer.YBase == 0)
                {
                    if (Buffer.Y < newRows - 1)
                    {
                        Buffer.Y++;
                        Buffer.Lines.Pop();
                    }
                    else
                    {
                        Buffer.YBase++;
                        Buffer.YDisp++;
                    }
                }
                else
                {
                    // Ensure ybase does not exceed its maximum value
                    if (Buffer.YBase < Math.Min(Buffer.Lines.MaxLength, Buffer.Lines.Length + countToInsert) - newRows)
                    {
                        if (Buffer.YBase == Buffer.YDisp)
                        {
                            Buffer.YDisp++;
                        }

                        Buffer.YBase++;
                    }
                }
            }

            Buffer.SavedY = Math.Min(Buffer.SavedY + linesToAdd, Buffer.YBase + newRows - 1);
        }

        Rearrange(toInsert, countToInsert);
    }

    void Rearrange(List<InsertionSet> toInsert, int countToInsert) { /* merges new blank lines into CircularList by rebuilding layout; see source */ }
    int[] GetNewLineLengths(List<BufferLine> wrappedLines, int oldCols, int newCols) { /* computes per-destination-line lengths, accounting for wide char at wrap boundary */ }
    struct InsertionSet { public BufferLine[] Lines; public int Start; public bool IsNull; public static InsertionSet Null => new InsertionSet { IsNull = true }; }
}
```

### ReflowStrategy helpers
```csharp
protected static int GetWrappedLineTrimmedLength(BufferLine line, BufferLine nextLine, int cols)
{
    // If this is the last row in the wrapped line, get the actual trimmed length
    if (nextLine == null)
    {
        return line.GetTrimmedLength();
    }

    // Detect whether the following line starts with a wide character and the end of the current line
    // is null, if so then we can be pretty sure the null character should be excluded from the line
    // length]
    bool endsInNull = !(line.HasContent(cols - 1)) && line.GetWidth(cols - 1) == 1;
    bool followingLineStartsWithWide = nextLine.GetWidth(0) == 2;

    if (endsInNull && followingLineStartsWithWide)
    {
        return cols - 1;
    }

    return cols;
}
```

### BufferLine helpers (signatures/behavior)
- `GetTrimmedLength()` returns display width of content (sums widths; buggy for wide-char edge cases was fixed locally earlier).
- `CopyCellsFrom(BufferLine src, int srcCol, int dstCol, int len)` uses `Array.Copy` after clamping; no-op on bad args.
- `ReplaceCells(start, end, fill)` fills [start, end).
- `Resize(cols, fill)` grows/shrinks backing array.

## What is needed from research
1. Compare this C# `ReflowNarrower` to the reference xterm.js `ReflowNarrower.ts` (and related reflow code) for the same era/behavior: identify logic differences that can cause content corruption on width decrease (not just tail garbage).
2. Focus on: wrapped-line gathering direction/rules, `destLineIndex`/`destCol` initialization, src/dest copy loop invariants, off-by-one in `GetNewLineLengths`, handling when `destCol==0` after subtraction, handling of wide chars at old/new boundaries, interaction with `IsWrapped` semantics (head vs continuation), and the case where a wrapped group starts at y=0 or spans viewport edge.
3. Explain the exact root cause for the observed symptom (chars from wrong source position copied into destination, e.g. `ABCDEFGHIJKLMNOPQRS3` / missing `r` in "consectetur").
4. Propose a minimal, safe C# fix consistent with this codebase style (no big refactor), with attention to not regressing reflow-wider or cursor handling.
5. Provide/describe a targeted test matrix (ASCII, wrapped continuation, CJK wide chars, cursor line, scrollback) to validate.

## Constraints
- Must not break existing xterm conformance fixtures (76 pass currently).
- Keep vendored-style C# (no NStack/ustring API changes needed).
- Do not suggest "match PuTTY" for cases where PuTTY is wrong (not relevant for ASCII reflow).
