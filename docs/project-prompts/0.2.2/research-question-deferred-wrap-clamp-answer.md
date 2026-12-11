### 1. How xterm.js & VT Engines Model Deferred Wrap (DECAWM)

In standard DEC VT100+ and modern terminal emulators, deferred wrap (also called **pending wrap** or the **xenl** / "last-column flag" behavior) occurs when a printable character is written into the rightmost column (`right`). The cursor does **not** immediately advance to the next line; instead, it stays logically on the last column in a pending-wrap state until the *next* printable character triggers a line wrap, or until a non-printing cursor-movement/erase sequence cancels or resolves that state.

#### Upstream `xterm.js` Representation vs. `XtermSharp`

* **Modern `xterm.js` (`InputHandler.ts` / `Buffer.ts`):** Upstream `xterm.js` uses an explicit boolean flag (`_wrapPending` / `isWrapped` state on the `InputHandler` / `Buffer` cursor tracker) while keeping `buffer.x` clamped within `[0, cols - 1]`. Because `buffer.x` never exceeds `cols - 1` in modern `xterm.js`, any escape sequence inspecting `buffer.x` (like `IND`, `ED`, `EL`, `CUP`, `CUB`, `CUF`) always sees `buffer.x == cols - 1`, and sequences that cancel pending wrap simply set `_wrapPending = false`.
* **Classic `XtermSharp` (`migueldeicaza/XtermSharp` lineage):** Earlier `xterm.js` versions (from which `migueldeicaza/XtermSharp` and `XtermSharp.Net` were ported) avoided a separate boolean flag by encoding pending wrap directly in the cursor X coordinate: writing at `right` increments `buffer.X` to `right + 1` (e.g., `cols` when `MarginMode` is off).



#### Trade-offs of the `X == right + 1` Representation

Encoding pending wrap as `buffer.X == right + 1` works seamlessly inside `Print()` (where `buffer.X + chWidth - 1 > right` detects the pending wrap on the next character), **provided every other handler in `InputHandler` and `Terminal` knows that `buffer.X` can momentarily equal `right + 1**`. When `buffer.X == cols` leaks into control functions or erase commands that assume `0 <= buffer.X < cols`, off-by-one bugs appear.

---

### 2. Why Allowing `X == bufferRow.Length` (`X == right + 1`) Breaks `t0006-IND` and `t0056-ED`

When `Print()` leaves `buffer.X == cols` (e.g., `10` on a 10-column terminal, or `80` on an 80-column terminal), subsequent non-printing sequences in `t0006-IND` and `t0056-ED` execute while `buffer.X == cols` instead of `cols - 1`:

#### Failure 1: `t0006-IND` (Index — `ESC D` / `0x84`)

1. **What `IND` does:** Moves the cursor down one line (`Y++`), scrolling the region if at `ScrollBottom`, **without changing column `X**`.
2. **What happens in `t0006-IND`:** A line fills all columns up to the right edge (`buffer.X` becomes `cols`), and then `ESC D` (`IND`) is sent, followed by another printable character (or cursor move).
3. **Why it broke:**
* In VT/xterm semantics, `IND` moves down one row; if the cursor was in pending-wrap at the last column, `IND` either preserves the column at `cols - 1` (canceling pending wrap so the next char writes at `cols - 1` on the new row) or, in `XtermSharp`'s `X == cols` model, leaves `buffer.X == cols` on the *new* row!
* When the next printable character arrives on the new row, `Print()` sees `buffer.X == cols > right`, assumes a wrap is still pending, and wraps *again* (or shifts subsequent characters by 1 column—producing the exact off-by-one shift where `7` becomes `8` in `t0006-IND`).
* Previously, Clamp A/B silently clamped `buffer.X` from `cols` down to `cols - 1` at the start of the next `Print()`, masking the fact that `IND` left `buffer.X == cols`!



#### Failure 2: `t0056-ED` (Erase in Display — `CSI Ps J`)

1. **What `ED` does:**
* `CSI 0 J` (or `CSI J`): Erase from cursor `(X, Y)` through the end of the screen.
* `CSI 1 J`: Erase from the beginning of the screen through cursor `(X, Y)` **inclusive**.


2. **Why it broke (`Expected "", actual "     !"`):**
* In `t0056-ED`, characters are printed up to the last column (`buffer.X` becomes `cols`, e.g., `!` is sitting at `cols - 1`), and then `CSI 1 J` (erase from start of display through cursor) or `CSI 0 J` is executed.
* Look at how `EraseInDisplay` / `EraseInLine` computes the erase range:
* For `CSI 1 J`: erases row `Y` from column `0` to `buffer.X` (or `buffer.X + 1`), or clamps `buffer.X` differently. Specifically, when `buffer.X == cols`, `EraseInLine(0, buffer.X)` or `CSI 0 J` (`EraseInLine(buffer.X, cols)`) receives `start = cols`, so `EraseInLine(cols, cols)` erases **0 cells** on the current line, leaving the character (`!`) at `cols - 1` unerased!
* With the old clamp, `Print()` never left `buffer.X == cols` across `Feed()` calls or before `ED` clamped/read it, or `ED` saw `cols - 1` and erased the last cell. When `buffer.X` stayed at `cols`, `CSI 0 J` started erasing at index `cols` (past the end of the row), leaving the trailing `"     !"` intact.





---

### 3. Conformance-Safe Stale-Cursor Guard vs. Deferred Wrap

To preserve both **deferred wrap** and **0.1.7 fuzz hardening** without rewriting the parser around a new boolean flag, separate the two concepts cleanly:

1. **Pending-wrap invariants in `Print()`:**
* Legitimate pending wrap is **only** valid when `wrapAroundMode` is `true` and `buffer.X == right + 1` (and `right < bufferRow.Length`).
* If `buffer.X > right + 1` (stale cursor from `DECCOLM` shrink, `DECSLRM` margin shrink, or hostile CSI), clamp `buffer.X` down to `right` (not `right + 1`, because a shrunk terminal should **not** synthesize a phantom pending wrap that wasn't earned by printing at the new right margin).
* If `!wrapAroundMode` (`DECAWM` off), pending wrap does not exist at all: clamp `buffer.X > right` to `right`.


2. **Resolve pending wrap (`buffer.X == right + 1`) on non-printing cursor/erase operations:**
* Any operation that moves the cursor vertically (`IND`, `RI`, `NEL`, `CUU`, `CUD`, `CUP`, `HVP`, `VPA`), horizontally (`CUB`, `CUF`, `CHA`, `HPA`, `CHT`, `CBT`, `BS`, `HT`, `CR`), or erases relative to the cursor (`ED`, `EL`, `ECH`, `DCH`, `ICH`) must operate on a **real cell column** `<= right` (or cancel pending wrap when moving).
* Specifically:
* **Cursor movement (`IND`, `RI`, `CUU`, `CUD`, `CUB`, etc.):** Before or after moving, clamp `buffer.X` to `Math.Min(buffer.X, right)` so moving vertically from the pending-wrap state lands on column `right` (`cols - 1`) with pending wrap cleared—preventing the next `Print()` from double-wrapping.
* **Erase (`ED` / `EL`):** Clamp effective cursor column `var cx = Math.Min(buffer.X, right)` when computing erase start/end bounds (and cancel pending wrap by setting `buffer.X = cx`), so `CSI 0 J` / `CSI 0 K` erases column `right` (`!`) and `CSI 1 J` / `CSI 1 K` includes column `right` without an out-of-bounds slice.





---

### 4. Minimal Fix

#### Step A: Fix Clamp A and Clamp B in `InputHandler.Print()`

Allow `buffer.X == right + 1` **only** when `wrapAroundMode` is active and `buffer.X` is at most `right + 1` (and within `bufferRow.Length`). Any stale cursor strictly beyond `right + 1` (e.g., after `DECCOLM` 132 -> 80 shrink) clamps to `right` so it writes at the right edge without triggering a spurious extra wrap:

```csharp
// Clamp A (start of Print, after resolving bufferRow):
// Legitimate pending wrap sets X == bufferRow.Length (cols) when Wraparound is enabled.
// Any X < 0 or X > bufferRow.Length is a stale/hostile cursor and must be clamped.
if (buffer.X < 0) buffer.X = 0;
int maxStartX = terminal.Wraparound ? bufferRow.Length : Math.Max(0, bufferRow.Length - 1);
if (buffer.X > maxStartX)
    buffer.X = Math.Max(0, bufferRow.Length - 1);

```

And inside the `Print()` loop (Clamp B):

```csharp
var right = terminal.MarginMode ? buffer.MarginRight : cols - 1;
if (right > bufferRow.Length - 1) right = Math.Max(0, bufferRow.Length - 1);

// Allow X == right + 1 ONLY as a valid pending-wrap state when Wraparound is on.
// If X > right + 1 (e.g. MarginRight shrank via DECSLRM) or Wraparound is off, clamp to right.
int maxLoopX = wrapAroundMode ? right + 1 : right;
if (buffer.X > maxLoopX)
    buffer.X = right;

```

*(Note: Because `bufferRow[buffer.X++]` only runs after `if (buffer.X + chWidth - 1 > right)` wraps `buffer.X` back to `MarginLeft` / `0`, and the `if (buffer.X + chWidth > bufferRow.Length) { continue; }` guard remains in place, `buffer.X` can never index out of bounds even on a 1-column terminal with a 2-cell wide CJK glyph.)*

#### Step B: Normalize `buffer.X` in `IND` and `ED` (and `EL`)

In `InputHandler.cs`, ensure vertical index and display/line erase normalize a pending-wrap `buffer.X` (`== cols` / `right + 1`) back to `right` (`cols - 1`):

```csharp
// Helper on InputHandler (or Buffer):
private void ClampPendingWrap()
{
    var buffer = _terminal.Buffer;
    int right = _terminal.MarginMode ? buffer.MarginRight : _terminal.Cols - 1;
    if (right < 0) right = 0;
    if (buffer.X > right)
        buffer.X = right;
}

```

Call `ClampPendingWrap()` at the entry of:

1. **`InputHandler.Index()` (`IND` / `ESC D`)** (and `ReverseIndex()` / `RI` if not already clamped):
```csharp
public void Index()
{
    ClampPendingWrap();
    // existing Y++ / Scroll logic
}

```


2. **`InputHandler.EraseInDisplay()` (`ED` / `CSI Ps J`)** and **`InputHandler.EraseInLine()` (`EL` / `CSI Ps K`)**:
```csharp
public void EraseInDisplay(int[] pars)
{
    ClampPendingWrap();
    // existing switch on pars[0] (0 = below, 1 = above, 2/3 = all)
}

public void EraseInLine(int[] pars)
{
    ClampPendingWrap();
    // existing switch on pars[0] (0 = right, 1 = left, 2 = all)
}

```



*(Check `Backspace()`, `CursorBackward()`, `CursorForward()`, and `CarriageReturn()` as well: if `Backspace()` does `buffer.X--` from `cols`, `cols - 1` erases the last character instead of `cols - 2` unless `ClampPendingWrap()` runs first—so calling `ClampPendingWrap()` before `BS`/`CUB` also aligns with xterm behavior.)*

---

### 5. Exact Regression Tests (`XtermSharp.Net.Tests`)

Add these tests to your conformance/input test suite (matching your `TerminalHarness` style):

```csharp
using XtermSharp.Net;
using Xunit;

namespace XtermSharp.Net.Tests.Conformance;

public sealed class DeferredWrapTests
{
    [Fact]
    public void Print_Wraps_After_Reaching_Right_Edge_Single_Feed()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 10, Rows = 5 });

        h.Feed("ABCDEFGHIJ12345");

        Assert.Equal("ABCDEFGHIJ", h.Screen()[0]);
        Assert.Equal("12345", h.Screen()[1]);
        Assert.Equal(5, h.CursorX);
        Assert.Equal(1, h.CursorY);
    }

    [Fact]
    public void Print_Preserves_PendingWrap_Across_Separate_Feed_Calls()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 10, Rows = 5 });

        h.Feed("ABCDEFGHIJ");
        Assert.Equal("ABCDEFGHIJ", h.Screen()[0]);
        Assert.Equal(10, h.CursorX);
        Assert.Equal(0, h.CursorY);

        h.Feed("K");
        Assert.Equal("ABCDEFGHIJ", h.Screen()[0]);
        Assert.Equal("K", h.Screen()[1]);
        Assert.Equal(1, h.CursorX);
        Assert.Equal(1, h.CursorY);
    }

    [Fact]
    public void Ind_At_PendingWrap_Moves_Down_Without_Double_Wrapping()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 10, Rows = 5 });

        // Fill row 0 (cursor at X=10 pending wrap), then IND (ESC D), then write 'Z'
        h.Feed("ABCDEFGHIJ\x1bDZ");

        Assert.Equal("ABCDEFGHIJ", h.Screen()[0]);
        // IND cancels pending wrap and keeps cursor on col 9 of row 1
        Assert.Equal("         Z", h.Screen()[1]);
        Assert.Equal("", h.Screen()[2]);
    }

    [Fact]
    public void Ed_From_Cursor_At_PendingWrap_Erases_Last_Column()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 10, Rows = 5 });

        // Fill row 0 so '!' is at col 9 and X=10 (pending wrap), then CSI 0 J (erase to end)
        h.Feed("123456789!\x1b[0J");

        Assert.Equal("", h.Screen()[0]);
    }

    [Fact]
    public void Stale_Cursor_After_Deccolm_Shrink_Does_Not_OutOfBounds_Or_DoubleWrap()
    {
        var h = new TerminalHarness(new TerminalOptions { Cols = 132, Rows = 5 });

        // Park cursor far right, shrink via DECCOLM (CSI ? 3 l -> 80 cols), then print
        h.Feed("\x1b[1;130H\x1b[?3lXY");

        Assert.True(h.CursorX <= h.Cols);
        Assert.Equal(0, h.CursorY);
    }
}

```