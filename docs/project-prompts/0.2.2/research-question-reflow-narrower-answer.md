## 1. Logic Differences vs. Upstream `xterm.js` `ReflowNarrower.ts`

This C# `ReflowNarrower` comes from an early `migueldeicaza/XtermSharp` snapshot that predates several critical `xterm.js` narrow-reflow bugfixes. Six specific divergences between this port and upstream `xterm.js` (`src/common/buffer/ReflowNarrower.ts`) cause content corruption, lost characters, and index exceptions when terminal width decreases:

1. **Skipping wrapped line groups containing the cursor (diverges from `xterm.js` cursor-tracking reflow):**
Lines 31–37 check `if (absoluteY >= y && absoluteY < y + wrappedLines.Count) continue;`. That check was an obsolete prototype assumption that a shell would redraw the prompt line. In `xterm.js`, `ReflowNarrower` **never** skips lines containing the cursor; it computes the cursor's linear offset inside `wrappedLines` before reflowing and maps `(Buffer.X, Buffer.Y)` onto the reflowed lines. Skipping the group causes `Buffer.Resize` to hard-truncate `Lines[0]` to `newCols` immediately afterward, destroying characters beyond `newCols`.
2. **Wrong `InsertionSet.Start` offset during bottom-to-top traversal:**
The outer loop iterates **backwards** (`y = Buffer.Lines.Length - 1` down to `0`), yet line 50 sets `Start = y + wrappedLines.Count + countToInsert`. Because `y` moves from bottom to top, `countToInsert` holds the number of lines inserted **below** `y`, not above it. Adding `countToInsert` shifts upper insertions downward into the wrong rows whenever more than one wrapped group reflows. Upstream `xterm.js` stores `start: y + wrappedLines.length` and accumulates `insertedAbove` while walking `toInsert` in reverse (top-to-bottom) inside `rearrange()`.
3. **Mutating `Buffer.Lines` via `Buffer.Lines.Pop()` mid-scan:**
When `Buffer.YBase == 0 && Buffer.Y < newRows - 1`, the `viewportAdjustments` loop calls `Buffer.Lines.Pop()` *inside* the `y` scan loop before `Rearrange()` has committed `toInsert`. Shrinking `Buffer.Lines.Length` mid-pass invalidates buffer length invariants for subsequent iterations and `Rearrange()`.
4. **Underflow (`destLineIndex == -1`) on empty wrapped lines (`cellsNeeded == 0`):**
If a wrapped group consists of lines with `IsWrapped == true` but `GetTrimmedLength() == 0` (e.g., erased with `EL`/`ED`), `destLineLengths` either has length `0` or `[0]`. Lines 59–64 execute:
```csharp
if (destCol == 0)
{
    destLineIndex--;
    destCol = destLineLengths[destLineIndex];
}

```


Decrementing `destLineIndex` to `-1` throws `IndexOutOfRangeException` on `destLineLengths[-1]`.
5. **Source/destination length drift when `GetNewLineLengths` and `GetWrappedLineTrimmedLength` disagree:**
The backward copy loop (`while (srcLineIndex >= 0)`) relies on the invariant $\sum \text{destLineLengths} = \sum \text{srcLineLengths}$. If `GetNewLineLengths` miscounts cells around wide-character wrap boundaries or trailing nulls at `oldCols - 1` (using a different rule than `GetWrappedLineTrimmedLength`), `destLineIndex` either hits `-1` early (`ArgumentOutOfRangeException` on `wrappedLines[-1]`) or finishes early leaving stale cells at column `0` of `wrappedLines[0]`.
6. **Cursor X clamped before `Reflow()` runs in `Buffer.Resize`:**
`Buffer.Resize` clamps `Buffer.X` to `newCols - 1` *before* calling `this.Reflow(newCols, newRows)`. If the cursor was at column `15` (`oldCols = 20`) and resized to `newCols = 10`, `ReflowNarrower` sees `X = 9` instead of `15` unless pre-clamp `X` is preserved across `Reflow()`.

---

## 2. Invariant & Edge-Case Analysis

* **Wrapped-line gathering (`y` traversal & `y == 0`):**
Gathering backwards (`while (nextLine.IsWrapped && y > 0)`) is sound: if scrollback eviction previously dropped the head of a wrapped paragraph so `Buffer.Lines[0].IsWrapped == true`, the loop stops at `y == 0` and preserves `IsWrapped = true` on `Buffer.Lines[0]`. However, `origCount = wrappedLines.Count` must be captured **before** `newLines.ForEach(l => wrappedLines.Add(l))` so `srcLineIndex` and `InsertionSet.Start` never confuse pre-existing lines with newly allocated blank lines.
* **`destLineIndex` / `destCol` initialization & zero-length guard:**
`GetNewLineLengths` must always return at least one element (`[0]` when `cellsNeeded == 0`), and every element must satisfy `0 <= len <= newCols` with no trailing zero element after non-zero elements. Before entering the copy loop, if `destLineLengths.Length == 1 && destLineLengths[0] == 0`, skip the copy loop entirely (all lines are already blank).
* **Backward `src`/`dest` copy loop invariants:**
Because `newLines` are appended at indices `[origCount .. origCount + linesToAdd - 1]` and `destLineIndex >= srcLineIndex` holds at every step when `newCols < oldCols` (except on `srcLineIndex == 0, destLineIndex == 0`, where `destCol <= srcCol`), copying backwards (`srcCol - cellsToCopy` $\to$ `destCol - cellsToCopy`) never overwrites unread source cells—**provided** $\sum \text{destLineLengths} == \sum_{i=0}^{\text{origCount}-1} \text{GetWrappedLineTrimmedLength}(i)$.
* **Wide characters at old and new boundaries:**
* *Old boundary (`oldCols`):* When a width-2 glyph didn't fit in column `oldCols - 1`, `line[oldCols - 1]` is `CharData.Null` (`!HasContent(oldCols - 1) && GetWidth(oldCols - 1) == 1`) and `nextLine.GetWidth(0) == 2`. Both `GetWrappedLineTrimmedLength` and `GetNewLineLengths` must exclude that single padding cell (`oldCols - 1`) so it is not re-emitted as a spurious space in the narrower layout.
* *New boundary (`newCols`):* When packing into `newCols`, if `currentCol + 2 > newCols` (i.e., `currentCol == newCols - 1` for `newCols >= 2`), `GetNewLineLengths` must finalize the current line at `currentCol` and place the width-2 glyph + spacer at columns `0..1` of the next line. The tail-clear block (`c = destLineLengths[i] .. limit`) then erases the orphaned leading half of the wide character at `newCols - 1`.
* *Degenerate `newCols == 1`:* A 2-cell glyph cannot fit in 1 column; treating `newCols == 1` as 1 cell per slot keeps $\sum \text{destLineLengths} == \sum \text{srcLineLengths}$ intact and avoids pushing `0` lengths.



---

## 3. Root-Cause Trace of the Failing Repros

### Test 1: `Narrow_RewrapsLongLineWithoutOrphanStubs` (`20x5` $\to$ `10x5`)

1. `h.Feed("ABCDEFGHIJKLMNOPQRSTUVWXYZ0123")` writes:
* `Lines[0]`: `"ABCDEFGHIJKLMNOPQRST"` (`IsWrapped = false`, length `20`)
* `Lines[1]`: `"UVWXYZ0123"` (`IsWrapped = true`, length `10`)
* Cursor: `Buffer.YBase = 0`, `Buffer.Y = 1`, `Buffer.X = 10`.


2. On `Resize(10, 5)`, `ReflowNarrower` gathers `wrappedLines = [Lines[0], Lines[1]]` with `y = 0, wrappedLines.Count = 2`.
3. `absoluteY = Buffer.YBase + Buffer.Y = 1` satisfies `1 >= 0 && 1 < 2`, hitting `continue;`. `ReflowNarrower` does nothing, and `Buffer.Resize` trims `Lines[0]` to 10 chars—destroying `"KLMNOPQRST"`.
4. **Why `ABCDEFGHIJKLMNOPQRS3` (20 chars) appeared in debug runs:** When `destLineLengths` had an off-by-one/stale `oldCols` length (e.g., `[20, 9]` or `[19, 10]`) and lines weren't trimmed before inspection, the backward copy loop wrote 1 cell (`'3'` from `Lines[1][9]`) into `Lines[0][19]` while leaving `Lines[0][0..18]` (`"ABCDEFGHIJKLMNOPQRS"`) untouched in-place.

### Test 2: `Narrow_RejoinsWrappedLines_NoSplitWordFragments` (`39x10` $\to$ `20x10`)

1. `"Lorem ipsum dolor sit amet, consectetur"` fills all 39 columns of `Lines[0]` (`'r'` is at index `38 = oldCols - 1`), and `" adipisci elit, sed eiusmod"` wraps onto `Lines[1]` (`IsWrapped = true`, length `27`).
2. Because the cursor sits on `Lines[1]` (`absoluteY == 1`), the cursor-skip check skips the entire group, leaving `Lines[0]` to be truncated at column `20` (`"Lorem ipsum dolor si"`) and losing `"t amet, consectetur"` completely.
3. Furthermore, whenever `GetNewLineLengths` or `GetWrappedLineTrimmedLength` drops `oldCols - 1` (index `38`, `'r'`)—counting `Lines[0]` as `38` cells instead of `39`—both `destLineLengths` and `srcCol` for `srcLineIndex = 0` start at `38`, copying `Lines[0][0..37]` (`"...consectetu"`) directly before `Lines[1][0..]` (`" adipisci el..."`) and silently dropping `'r'`.

---

## 4. Minimal, Safe C# Fix

### A. `ReflowNarrower.cs` (drop-in replacement matching existing style)

* Computes `destLineLengths` using the exact same `GetWrappedLineTrimmedLength` cell stream as the copy loop.
* Tracks cursor position `(Buffer.X, Buffer.Y)` across reflowed groups instead of skipping groups containing the cursor.
* Fixes `InsertionSet.Start = y + origCount` and walks `toInsert` top-to-bottom in `Rearrange`.
* Defers `Buffer.Lines.Pop()` until after `Rearrange` so `Buffer.Lines` indices stay consistent during traversal.

```csharp
class ReflowNarrower : ReflowStrategy
{
    public override void Reflow(int newCols, int newRows, int oldCols, int oldRows)
    {
        List<InsertionSet> toInsert = new List<InsertionSet>();
        int countToInsert = 0;
        int deferredPops = 0;

        for (int y = Buffer.Lines.Length - 1; y >= 0; y--)
        {
            BufferLine nextLine = Buffer.Lines[y];
            int lineLength = nextLine.GetTrimmedLength();
            if (!nextLine.IsWrapped && lineLength <= newCols)
            {
                continue;
            }

            List<BufferLine> wrappedLines = new List<BufferLine>();
            wrappedLines.Add(nextLine);
            while (nextLine.IsWrapped && y > 0)
            {
                nextLine = Buffer.Lines[--y];
                wrappedLines.Insert(0, nextLine);
            }

            int origCount = wrappedLines.Count;
            int lastLineLength = wrappedLines[origCount - 1].GetTrimmedLength();
            int[] destLineLengths = GetNewLineLengths(wrappedLines, oldCols, newCols);
            int linesToAdd = destLineLengths.Length - origCount;

            // Track cursor if it resides within this wrapped line group
            int absoluteY = Buffer.YBase + Buffer.Y;
            bool cursorInGroup = absoluteY >= y && absoluteY < y + origCount;
            int cursorOffset = 0;
            if (cursorInGroup)
            {
                int cursorRelY = absoluteY - y;
                for (int i = 0; i < cursorRelY; i++)
                {
                    cursorOffset += GetWrappedLineTrimmedLength(wrappedLines, i, oldCols);
                }
                int maxCurLineLen = GetWrappedLineTrimmedLength(wrappedLines, cursorRelY, oldCols);
                cursorOffset += Math.Min(Math.Max(Buffer.X, 0), maxCurLineLen);
            }

            int trimmedLines;
            if (Buffer.YBase == 0 && Buffer.Y != Buffer.Lines.Length - 1)
            {
                trimmedLines = Math.Max(0, Buffer.Y - Buffer.Lines.MaxLength + linesToAdd);
            }
            else
            {
                trimmedLines = Math.Max(0, Buffer.Lines.Length - Buffer.Lines.MaxLength + linesToAdd);
            }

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
                    Start = y + origCount,
                    Lines = newLines.ToArray()
                });

                countToInsert += newLines.Count;
            }

            newLines.ForEach(l => wrappedLines.Add(l));

            // Copy buffer data backwards to avoid overwriting unread source cells
            int destLineIndex = destLineLengths.Length - 1;
            int destCol = destLineLengths[destLineIndex];
            if (destCol == 0 && destLineIndex > 0)
            {
                destLineIndex--;
                destCol = destLineLengths[destLineIndex];
            }

            int srcLineIndex = origCount - 1;
            int srcCol = lastLineLength;
            while (srcLineIndex >= 0 && destLineIndex >= 0 && destCol > 0)
            {
                if (srcCol == 0)
                {
                    srcLineIndex--;
                    if (srcLineIndex < 0)
                        break;
                    srcCol = GetWrappedLineTrimmedLength(wrappedLines, srcLineIndex, oldCols);
                    continue;
                }

                int cellsToCopy = Math.Min(srcCol, destCol);
                wrappedLines[destLineIndex].CopyCellsFrom(
                    wrappedLines[srcLineIndex],
                    srcCol - cellsToCopy,
                    destCol - cellsToCopy,
                    cellsToCopy);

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
                    if (srcLineIndex >= 0)
                        srcCol = GetWrappedLineTrimmedLength(wrappedLines, srcLineIndex, oldCols);
                }
            }

            // Clear stale cells after reflowed content (including wide-char spacer remnants)
            for (int i = 0; i < wrappedLines.Count; i++)
            {
                var line = wrappedLines[i];
                int keep = i < destLineLengths.Length ? destLineLengths[i] : 0;
                int limit = Math.Min(newCols, line.Length);
                for (int c = keep; c < limit; c++)
                {
                    line[c] = CharData.Null;
                }
            }

            // Adjust viewport / scrollback offsets
            int viewportAdjustments = linesToAdd - trimmedLines;
            while (viewportAdjustments-- > 0)
            {
                if (Buffer.YBase == 0)
                {
                    if (Buffer.Y < newRows - 1)
                    {
                        Buffer.Y++;
                        deferredPops++;
                    }
                    else
                    {
                        Buffer.YBase++;
                        Buffer.YDisp++;
                    }
                }
                else
                {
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

            // Restore mapped cursor coordinates if cursor belonged to this wrapped group
            if (cursorInGroup)
            {
                int remaining = cursorOffset;
                int newRelY = destLineLengths.Length - 1;
                int newX = destLineLengths[newRelY];
                for (int d = 0; d < destLineLengths.Length; d++)
                {
                    int dLen = destLineLengths[d];
                    if (remaining < dLen || d == destLineLengths.Length - 1)
                    {
                        newRelY = d;
                        newX = Math.Min(remaining, newCols);
                        break;
                    }
                    remaining -= dLen;
                }

                int newAbsY = y + newRelY - trimmedLines;
                Buffer.Y = Math.Max(0, Math.Min(newRows - 1, newAbsY - Buffer.YBase));
                Buffer.X = Math.Max(0, Math.Min(newCols - 1, newX));
            }

            Buffer.SavedY = Math.Min(Buffer.SavedY + linesToAdd, Buffer.YBase + newRows - 1);
        }

        Rearrange(toInsert, countToInsert);

        while (deferredPops-- > 0 && Buffer.Lines.Length > newRows)
        {
            Buffer.Lines.Pop();
        }
    }

    void Rearrange(List<InsertionSet> toInsert, int countToInsert)
    {
        if (toInsert.Count == 0 || countToInsert <= 0)
            return;

        int oldLen = Buffer.Lines.Length;
        int totalLen = oldLen + countToInsert;
        int trimmed = Math.Max(0, totalLen - Buffer.Lines.MaxLength);
        int finalLen = totalLen - trimmed;

        BufferLine[] merged = new BufferLine[totalLen];
        int srcIdx = 0;
        int dstIdx = 0;

        // toInsert was collected bottom-to-top; iterate top-to-bottom so Start offsets align
        for (int i = toInsert.Count - 1; i >= 0; i--)
        {
            InsertionSet set = toInsert[i];
            while (srcIdx < set.Start && srcIdx < oldLen)
            {
                merged[dstIdx++] = Buffer.Lines[srcIdx++];
            }
            for (int j = 0; j < set.Lines.Length; j++)
            {
                merged[dstIdx++] = set.Lines[j];
            }
        }
        while (srcIdx < oldLen)
        {
            merged[dstIdx++] = Buffer.Lines[srcIdx++];
        }

        Buffer.Lines.Length = finalLen;
        for (int i = 0; i < finalLen; i++)
        {
            Buffer.Lines[i] = merged[i + trimmed];
        }
    }

    static int[] GetNewLineLengths(List<BufferLine> wrappedLines, int oldCols, int newCols)
    {
        List<int> newLineLengths = new List<int>();
        int currentCol = 0;

        for (int lineIdx = 0; lineIdx < wrappedLines.Count; lineIdx++)
        {
            BufferLine line = wrappedLines[lineIdx];
            int srcLen = Math.Min(GetWrappedLineTrimmedLength(wrappedLines, lineIdx, oldCols), line.Length);

            for (int col = 0; col < srcLen; col++)
            {
                int w = line.GetWidth(col);
                if (w == 2 && newCols >= 2)
                {
                    if (currentCol + 2 > newCols)
                    {
                        newLineLengths.Add(currentCol);
                        currentCol = 0;
                    }

                    currentCol += 2;
                    if (currentCol == newCols)
                    {
                        newLineLengths.Add(currentCol);
                        currentCol = 0;
                    }

                    // Skip the trailing width-0 spacer cell belonging to this wide character
                    if (col + 1 < srcLen)
                    {
                        col++;
                    }
                }
                else
                {
                    currentCol++;
                    if (currentCol == newCols)
                    {
                        newLineLengths.Add(currentCol);
                        currentCol = 0;
                    }
                }
            }
        }

        if (currentCol > 0 || newLineLengths.Count == 0)
        {
            newLineLengths.Add(currentCol);
        }

        return newLineLengths.ToArray();
    }

    struct InsertionSet
    {
        public BufferLine[] Lines;
        public int Start;
        public bool IsNull;
        public static InsertionSet Null => new InsertionSet { IsNull = true };
    }
}

```

### B. `Buffer.Resize` Cursor Preservation Guard

In `Buffer.Resize(int newCols, int newRows)`, ensure `Buffer.X` is clamped to `newCols - 1` **after** `this.Reflow(newCols, newRows)` (or pass pre-clamp `X` into `Reflow`), and ensure `if (cols > newCols)` runs even if `IsReflowEnabled` is `false` (alternate screen buffer):

```csharp
if (IsReflowEnabled)
{
    this.Reflow(newCols, newRows);
}

// Clamp cursor X after Reflow so ReflowNarrower sees the pre-shrink column offset
if (x >= newCols)
{
    x = Math.Max(0, newCols - 1);
}

// Trim the end of the line off if cols shrunk
if (cols > newCols)
{
    for (int i = 0; i < lines.MaxLength; i++) lines[i]?.Resize(newCols, CharData.Null);
}

```

---

## 5. Targeted Validation Test Matrix

| Test Case | Setup & Input | Resize Action | Expected Post-Resize Invariant |
| --- | --- | --- | --- |
| **1. ASCII single-wrap rewrap** | `20x5`, `"ABCDEFGHIJKLMNOPQRSTUVWXYZ0123"` (30 chars) | `Resize(10, 5)` | Row 0=`"ABCDEFGHIJ"`, Row 1=`"KLMNOPQRST"`, Row 2=`"UVWXYZ0123"`, Row 3=`""`, `Cursor=(9, 2)` |
| **2. Exact-column boundary continuation** | `39x10`, `"Lorem ipsum dolor sit amet, consectetur"` + `" adipisci elit, sed eiusmod"` | `Resize(20, 10)` | Joined wrapped rows equal exact 66-char original string (`"consectetur adipisci"` intact, `'r'` preserved) |
| **3. Multiple disjoint wrapped groups** | `20x10`, Group A (25 chars) + `\r\n` + plain line `"SHORT"` + `\r\n` + Group B (25 chars) | `Resize(10, 10)` | Group A occupies rows 0–2, `"SHORT"` stays intact at row 3, Group B occupies rows 4–6 (`InsertionSet.Start` ordering) |
| **4. CJK wide char straddling `newCols**` | `10x5`, `"abcd漢ef"` (cols 0..3=`"abcd"`, 4..5=`"漢"`, 6..7=`"ef"`) | `Resize(5, 5)` | Row 0=`"abcd"` (`Cell(4,0)` is `CharData.Null`, no orphan half-glyph), Row 1=`"漢ef"` (`IsWrapped=true`) |
| **5. CJK wide char padded at `oldCols - 1**` | `9x5`, `"12345678"` + `"漢ab"` (`"漢"` wrapped to row 1 col 0, leaving padding null at row 0 col 8) | `Resize(6, 5)` | Padding null at old col 8 is stripped (`GetWrappedLineTrimmedLength == 8`), producing `"123456"`, `"78漢"`, `"ab"` with no phantom space |
| **6. Cursor on first line of wrapped group** | `20x5`, 30 chars, then `\x1b[1;16H` (cursor at `X=15, Y=0`) | `Resize(10, 5)` | Cursor maps to `(X=5, Y=1)` on `"KLMNOPQRST"`, not `(9, 0)` or `(5, 2)` |
| **7. Scrollback full (`MaxLength` eviction)** | `20x5` (`scrollback=5`, `MaxLength=10`), feed 12 lines so `YBase > 0`, bottom line is 30 chars | `Resize(10, 5)` | Oldest scrollback line evicted cleanly, `Lines.Length <= 10`, bottom 3 rows show `"ABCDEFGHIJ"`, `"KLMNOPQRST"`, `"UVWXYZ0123"` |
| **8. Empty soft-wrapped line (`cellsNeeded == 0`)** | `20x5`, 25 chars then `\x1b[1;1H\x1b[0J` (clears text while `Lines[1].IsWrapped` remains `true`) | `Resize(10, 5)` | No `IndexOutOfRangeException` on `destLineLengths[-1]` |
| **9. Narrow then widen round-trip** | `20x5`, `"ABCDEFGHIJKLMNOPQRSTUVWXYZ0123"` | `Resize(10, 5)` $\to$ `Resize(20, 5)` | Restores Row 0=`"ABCDEFGHIJKLMNOPQRST"`, Row 1=`"UVWXYZ0123"`, Row 2=`""` (verifies `IsWrapped` flags preserved for `ReflowWider`) |
