# Deep research question: Initial terminal/PTY size is 80x24 until first manual resize (XtermSharp.Net.Avalonia + host integration)

## Audience / context
You are helping debug a .NET terminal emulator stack. The target reader knows nothing about this project. This document is self-contained.

## What this project is
- **XtermSharp.Net**: C# VT/xterm-style terminal engine (headless). Terminal has `Cols`/`Rows` and `Resize(cols, rows)`.
- **XtermSharp.Net.Avalonia**: Avalonia control (`TerminalControl`) that renders the engine and bridges I/O/resize via `TerminalBridge`.
- **CsSshClient** (separate repo/app) hosts the control and connects to a real SSH PTY (SSH.NET). The PTY has its own cols/rows.
- Symptom was observed in the CsSshClient desktop app but the fix may span control + host integration.

## Reported symptom (#1)
When a terminal session starts (especially in a layout where the pane is already narrow/non-default), the remote PTY/shell initially behaves as **80x24**. Only after the user manually resizes the window/pane does the content reflow to the real size.

This causes wrong wrapping/layout immediately after connect (and can combine badly with reflow bugs).

## Current control behavior (XtermSharp.Net.Avalonia)
- `TerminalControl` computes cell metrics from font.
- `MeasureOverride` returns `Terminal.Cols * _cellWidth` by `Terminal.Rows * _cellHeight`.
- `ArrangeOverride` computes `cols = floor(finalSize.Width/_cellWidth)`, `rows = floor(finalSize.Height/_cellHeight)`, clamps to min 2x1, and if changed calls `_bridge.NotifyViewportResized(cols, rows, pixelW, pixelH)`.
- It does NOT explicitly notify on attach; it relies on arrange/layout pass.
- `OnAttachedToVisualTree` starts frame timer only.

`TerminalBridge` (not fully shown here) is responsible for applying resize to `Terminal.Resize(...)` and raising a resized event / calling host callback; host is expected to send PTY resize (SIGWINCH equivalent).

## Likely failure modes
1. Initial arrange happens before the control has final non-default bounds (or before host subscribes), so no PTY resize is sent.
2. Engine defaults to 80x24 (common) and host never sends an initial PTY resize, only sends on later resize events.
3. Host attaches PTY before control reports size; first resize event is missed.
4. `ArrangeOverride` only notifies on change from `_lastReportedCols/_lastReportedRows` (initially 0) - should fire once, but may fire before SSH channel is ready; host may ignore.
5. Re-attach/reconnect/new session keeps old PTY size and no resize is resent.
6. Multiple layout passes produce same size so no event; but actual PTY still 80x24.

## What is needed from research
1. What is the correct lifecycle contract for terminal size in an xterm.js-style terminal + real PTY: when must cols/rows be computed and when must PTY resize be sent?
2. For an Avalonia control, where should initial size be reported (constructor, attach, first arrange, size changed, or explicit "ready" handshake) so the host can send PTY resize reliably?
3. How to make this robust when:
   - control is attached before SSH session is ready,
   - SSH session becomes ready before final arrange,
   - session is reattached,
   - font metrics change (cell size changes => cols/rows change).
4. Propose a small API/behavior contract for `TerminalBridge`/`TerminalControl` and for the host (CsSshClient) to avoid 80x24 startup: e.g. "raise Resized on first computed size and expose current size for host to push on connect".
5. Suggest automated tests (Avalonia headless) for "initial size reported once on attach/startup" and "resize resent on reattach/font change" without real SSH.

## Constraints
- Must not spam PTY resize on every frame (only real changes, but must not miss initial real size).
- Must work on Windows desktop (CsSshClient) and with Avalonia layout timing.
- Keep changes small; prefer deterministic contract over timing hacks.
- Any host-side fix lives in CsSshClient repo; this question should state required host contract clearly.
