# Project context (for external research / target AI knows nothing)

## Project
- Name: **XtermSharp.Net** (C# / .NET terminal emulator engine + Avalonia control)
- Repo root (this project): `XtermSharp.Net/` (standalone git repo). Build/test commands run from `XtermSharp.Net/`.
- Solution: `XtermSharp.Net.slnx`
- Target frameworks: `net8.0;net10.0` (multi-target). Tests also multi-target.
- Test framework: xUnit (`xunit.v3.mtp-off` package style in engine tests).
- Packages: `XtermSharp.Net` (headless VT/xterm engine, no UI deps) and `XtermSharp.Net.Avalonia` (Avalonia control/renderer bridge).

## What it is
A C# terminal emulation engine/vendor evolution derived from the xterm.js model (original upstream lineage: migueldeicaza/XtermSharp; local fork/vendor history). It parses VT/ANSI escape sequences and maintains terminal buffer state (cells, attributes, scrollback, cursor, wrap, reflow). It is used by a parent desktop SSH client (CsSshClient) but this repo is the terminal library itself.

## Relevant source layout
- `src/XtermSharp.Net/` - engine (Terminal.cs, Buffer.cs, BufferLine.cs, BufferSet.cs, CharData.cs, ReflowNarrower.cs, ReflowWider.cs, ReflowStrategy.cs, CircularList.cs, TerminalOptions.cs, etc.)
- `src/XtermSharp.Net/InputHandlers/InputHandler.cs` - escape/CSI/print parser and dispatch.
- `src/XtermSharp.Net.Avalonia/` - Avalonia control/bridge/renderer.
- `tests/XtermSharp.Net.Tests/` - engine tests.
  - `Conformance/XtermEscapeSequenceTests.cs` - xterm.js escape-sequence conformance fixtures (`Fixtures/XtermEscapeSequences/*.in` + `*.text`, 76 pass currently).
  - `TerminalHarness.cs` - test harness (feeds bytes, inspects viewport via ITerminalBuffer/IBufferLine).
- `tests/XtermSharp.Net.Avalonia.Tests/` - Avalonia headless tests.

## How to run
From `XtermSharp.Net/`:
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug -f net10.0`
- `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug -f net10.0`

## Current 0.2.2 work (visual regression fixes)
Plan: `docs/project-prompts/0.2.2-visual-reflow-erase-regressions.md` and `docs/project-prompts/0.2.2/plan.md`.
Evidence source: PuTTY-vs-CsSshClient screenshot captures in parent workspace `Temporary-todo/visual-errors/` (reflow/resize, mc initial size, history/backspace erase, 256-color, Unicode v3).

Defect classes:
- #1 Initial PTY size sync (80x24 until resize) - primarily CsSshClient.Desktop integration; Avalonia control-side contract also relevant.
- #2 Width-decrease reflow fractures wrapped lines into orphan stubs/split CJK tails and leaves stray cleared-cell artifacts. Engine: `Buffer.Resize` + `ReflowNarrower`/`ReflowWider`/`BufferLine`.
- #3 History/backspace erase corruption (PSReadLine/readline Up/Down/Backspace leaves stale tail / duplicated tail). Engine: `Terminal.Backspace` + `InputHandler` CSI EL/CHA/CUB/CUF/ECH/ED.

## Current status (2026-12-11)
- 76 xterm conformance tests pass, 5 new reflow repro tests are skipped (failing), 0 failed.
- Small safe partial fix committed: `ReflowNarrower` now clears full reflow tail (not just 1 cell).
- Open blocker A: narrow reflow still corrupts content (see `research-question-reflow-narrower.md`).
- Open blocker B: deferred-wrap/pending-wrap is broken by 0.1.7 fuzz-hardening cursor clamp in `InputHandler.Print`; naive fix restores wrap but breaks xterm conformance `t0006-IND` and `t0056-ED` (see `research-question-deferred-wrap-clamp.md`).
- Not started: #3 erase/history fix, Avalonia render/initial-size tests.

## Key semantics (important)
- `BufferLine.IsWrapped == true` means this line is a continuation of the previous line (soft-wrapped). The head line is not marked wrapped.
- Cursor model in Print(): writing a char at last column increments `X` to `cols` (one past right edge). Next printable char triggers wrap when `X + chWidth - 1 > right` and DECAWM (`Wraparound`) is on. (No explicit wrapPending flag.)
- `CharData.Null` is the empty/default cell (`Code==0, Rune='\u0200', Width=1`). `BufferCell` is the public readonly snapshot (Code/Width/IsEmpty/Text).
- `Buffer.Resize` shrinks line arrays after reflow when cols decreased.
