# 0.2.27 - Synchronized output (DEC 2026) (plan)

## Overview

Implement DEC private mode 2026 (synchronized output): while enabled, the terminal defers its dirty-row update range so a host redraws only once when the application ends the synchronized period. This prevents TUI flicker for applications that emit many partial updates.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility`, slice **G7** (scope extended 2026-12-23 after G0-G6).
- Related prior versions in this project: 0.2.20-0.2.26 (G0-G6, all tagged).

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:

- `CSI ? 2026 h` / `CSI ? 2026 l` handling (private modes only).
- Terminal state + update-range deferral (`Terminal.cs`).
- Reset behavior on RIS and DECSTR.
- Unit tests (`tests/XtermSharp.Net.Tests/SynchronizedOutputTests.cs`).
- Windows + Debian Linux rig verification evidence.

Out of scope:

- Timeout/watchdog for a stuck synchronized update (no clock in the engine; documented follow-up for hosts).
- DECRQM (`CSI ? Ps $ p`) mode query.
- Renderer changes (`XtermSharp.Net.Skia`, `XtermSharp.Net.Avalonia`).
- Other modes, G8 (styled underlines), G9 (OSC 133), inline graphics.
- Fixture `.in`/`.text` edits.

## Architecture / current behavior

- Private mode set/reset: `src/XtermSharp.Net/InputHandlers/TerminalModeSetExtensions.cs` (set switch around `case 2004`, reset switch around `case 2004`; existing examples: `1004`, `1049`, `2004`).
- Update range: `src/XtermSharp.Net/Terminal.cs` fields `refreshStart`/`refreshEnd`, methods `UpdateRange(int y)`, `Refresh(int startRow, int endRow)`, `GetUpdateRange(out int startY, out int endY)`, `ClearUpdateRange()`. Hosts read the range after feeding and clear it after redrawing.
- Reset paths: `Terminal.Setup()` (initial/full reset) and `Terminal.SoftReset()` (DECSTR) already reset mode flags (e.g. `InsertMode`, `NewLineMode`, `BracketedPasteMode`).
- Reference semantics (xterm.js `InputHandler.ts`): `?2026h` sets `synchronizedOutput = true`; `?2026l` clears it and requests a refresh; DECRQM reports the mode. RIS resets private modes.

## Design

- Add to `Terminal`: a `bool synchronizedOutput` field, a public read-only `SynchronizedOutput` property, and pending-range fields (`pendingRefreshStart`/`pendingRefreshEnd`).
- `UpdateRange(y)`:
  - when `SynchronizedOutput` is false: current behavior (accumulate into `refreshStart`/`refreshEnd`);
  - when true: accumulate into the pending range instead.
- On `?2026l` (end): clear the flag, merge the pending range into the visible range (union with any pre-existing dirty range), reset the pending range.
- On `?2026h` (begin): set the flag (idempotent; a repeated set does not nest).
- `ClearUpdateRange()` must not discard the pending range while synchronized (a host clearing the visible range mid-sync must not lose rows).
- `Refresh(startRow, endRow)` goes through `UpdateRange`, so refreshes triggered by other sequences during the synchronized period are deferred too - intended.

## Decisions / choices

1. **DECSTR (soft reset) behavior** - clear the synchronized-output flag on DECSTR.
   Comment/Reason: a stuck synchronized state would freeze the display; clearing on soft reset is the safe, testable behavior. xterm.js resets private modes on RIS; DECSTR parity to be noted in evidence.
2. **End-of-sync refresh range** - publish the merged pending range (not an unconditional full-screen refresh).
   Comment/Reason: more precise than xterm.js' full-refresh request and deterministic to test; the host contract is range-based.
3. **Timeout** - none in the engine.
   Comment/Reason: no clock/timer in the engine; host may force end via reset or its own timeout (documented follow-up).
4. **Repeated `?2026h`** - single boolean, one `?2026l` ends the period.
   Comment/Reason: matches xterm.js boolean semantics; no nesting depth.

## Phased tasks

1. Record baseline evidence (no `?2026` handler; current range API).
2. Implement mode handling + deferral + reset paths.
3. Add unit tests (deferral, flush on end, idempotence, reset paths, clear-range safety, content still written while synced).
4. Run verification on Windows.
5. Run verification on the Debian Linux rig.
6. Record evidence, commit per Tx, tag `v0.2.27` when green.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`
- Debian rig (`pwshdotnet@192.168.0.12`): same relevant `dotnet test` verification.

## Dependencies / handoff

- Depends on the completed G0-G6 baseline (`v0.2.26`) already on `main`.
- Independent of G8/G9; no `CsSshClient.net` changes.

## Outcome / evidence

### T1 baseline (2026-12-23, Windows)

- `TerminalModeSetExtensions.cs`: no `case 2026` in either private-mode switch (set switch ends at `case 2004`, reset switch ends at `case 2004`) - DEC 2026 not implemented.
- No DECRQM (`CSI ? Ps $ p`) handler in `src/XtermSharp.Net/InputHandlers/` - mode reporting not available.
- Update-range API (current contract): `Terminal.UpdateRange(int y)`, `Terminal.Refresh(int startRow, int endRow)`, `Terminal.GetUpdateRange(out int startY, out int endY)`, `Terminal.ClearUpdateRange()`; fields `refreshStart = Int32.MaxValue`, `refreshEnd = -1`.
- Reset paths: `Terminal.Setup()` (RIS/initial) and `Terminal.SoftReset()` (DECSTR, `CSI ! p` → `InputHandler` line 124) both end with `Refresh(0, Rows - 1)`.
- Conformance corpus: no DEC 2026 fixture; `not_implemented.txt` empty; 76/76 passing (net8.0+net10.0) on Windows + Debian rig (0.2.26 evidence).

### T4 verification (Windows, 2026-12-23)

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **XtermSharp.Net.Tests Passed 114/114** (105 prior + 9 new DEC 2026 tests), **Skia 14/14**, **Avalonia 122/122**, Failed 0 (net8.0 + net10.0 each).

### T5 verification (Debian Linux rig, 2026-12-23)

- Rig: `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), SSH via Windows OpenSSH agent. Code at `aa12c9f` transferred as git bundle and checked out as rig branch `verify-0.2.27` (rig repo restored to its prior detached HEAD `3920d67` and temp branches/bundles removed afterwards).
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **XtermSharp.Net.Tests Passed 114/114**, **Skia 14/14**, **Avalonia 122/122**, Failed 0 (net8.0 + net10.0 each).

### Completion

- T1-T5 done; Windows + Debian Linux rig verification green. Lightweight tag `v0.2.27` created on the final verified commit.
