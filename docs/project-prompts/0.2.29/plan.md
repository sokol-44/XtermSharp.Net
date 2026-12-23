# 0.2.29 - OSC 133 shell integration (plan)

## Overview

Implement engine-side support for semantic prompt/command markers emitted by shell integration scripts (`OSC 133;A/B/C/D/P`): parse them, attach markers to the normal-buffer lines where they occur, keep them consistent across scrolling/reflow, and expose them to hosts through additive public API.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility`, slice **G9** (scope extended 2026-12-23; after G7 `v0.2.27` and G8 `v0.2.28`).
- OSC 133 was a Tier 3 "optional" item explicitly promoted into scope on 2026-12-23.

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:

- `OSC 133;A/B/C/D/P` parsing (BEL/ST terminated; optional parameters, exit code on `D`).
- Per-line marker storage in the normal buffer + host-visible API.
- Alt-screen ignore rule.
- Reflow/resize marker survival semantics.
- Tests + Windows/Debian rig verification.

Out of scope:

- Host UI: prompt decorations, click-to-move, command status badges, jump-to-prompt in `CsSshClient.net` (separate host wiring).
- VSCode `OSC 633`, iTerm2 `OSC 1337` shell-integration variants, Kitty extensions.
- OSC 8/title/clipboard/color OSCs (already implemented), G7/G8 slices, inline graphics, Kitty keyboard, DEC 2027.
- Fixture `.in`/`.text` edits.

## Architecture / current behavior

- OSC handler registration: `InputHandler.cs` `parser.SetOscHandler(id, data => ...)` (lines ~276-332 for 0/1/2/4/8/10/11/12/52/104/110/111/112). Fallback: `SetOscHandlerFallback` -> `terminal.Error("Unknown OSC code", ...)`; unknown OSCs are otherwise ignored.
- OSC identifier/payload split happens in `EscapeSequenceParser` (`OscEnd`): `int.TryParse(osc.AsSpan(0, idx), out int identifier)` then `content = osc.Substring(idx + 1)`.
- OSC extension pattern: `InputHandlers/HyperlinkOscExtensions.cs` (`terminal.OscHyperlink(data)` storing `Terminal.CurrentHyperlink`), `TerminalColorOscExtensions.cs`.
- Buffer model: `BufferLine` = `CharData[]` + `IsWrapped`; no marker/annotation concept. `Buffer` owns `Lines` (circular list) with scrollback; lines are pushed/trimmed on scroll.
- Alt screen: `BufferSet.ActivateAltBuffer/ActivateNormalBuffer` swap `Buffer` instances; alt buffer has no scrollback.
- Reflow: `Terminal.Resize` reflows via `ReflowNarrower`/wider path, which moves content between `BufferLine` instances (lines can be split/merged).
- Host surface: `ITerminalDelegate` (interface - adding members would break implementers) plus `Terminal` events (`DataEmitted`, `BellEvent`, `LineFeedEvent`, `Scrolled`, `CursorStyleChanged`, `ClipboardWrite`, `ClipboardQuery`). `TerminalDelegate` is the no-op base class.
- Public API baselines: `PublicAPI.Shipped/Unshipped.txt` (RS0016/RS0017 enforced).

## Design decisions

1. **Marker storage** - per-line marker flags on `BufferLine` (`[Flags]` enum: prompt start / command start / output start / command end) plus the `D` exit code on the line, rather than a separate marker list keyed by line id.
   Comment/Reason: `A` and `B` commonly arrive on the same line, so a single enum value is not enough; a flags field handles co-located markers. A detached marker list would need line-id tracking across scrollback trimming and reflow (xterm.js Marker machinery) - much larger. Trade-off: two commands ending on the same line collapse into one marker/exit code; acceptable and documented.
2. **Host API** - additive `Terminal` event (e.g. `ShellIntegrationMarker` with marker type + line + exit code) plus per-line query properties on `IBufferLine`/`BufferCell`-style read-only projection.
   Comment/Reason: `ITerminalDelegate` is a public interface; adding members is a breaking change for hosts. Events + queryable line data are additive and match the existing `Terminal` event pattern. Public API baselines updated.
3. **Alt-screen behavior** - markers are tracked only in the normal buffer; OSC 133 received while the alt buffer is active is ignored.
   Comment/Reason: matches xterm.js shell-integration behavior (vim/less on alt screen are not shell prompts) and avoids polluting the alt buffer, which is cleared on switch.
4. **Exit code parsing** - `133;D` (no parameter) => exit code unknown (`-1`); `133;D;<n>` => `n`; non-numeric => `-1`.
   Comment/Reason: shell scripts emit `D` with or without the status; never guess a value.
5. **Other parameters** - `P` (prompt kind) and extra `;`-separated parameters (e.g. `A;k=s`, `D;0;aid=...`) are parsed but not stored beyond the marker.
   Comment/Reason: keeps the model minimal; parameters are informational for UI add-ons that are out of scope here.
6. **Reflow semantics** - a marker stays attached to the `BufferLine` it was set on; when reflow splits a line, the marker stays with the segment that keeps the line identity (first segment), and is never duplicated.
   Comment/Reason: deterministic and testable; exact xterm.js marker reflow behavior is richer but out of scope for engine-side markers.
7. **Malformed input** - unknown marker letter, empty payload, oversized payload, or `OSC 133` without `;` are ignored (no throw, no marker).
   Comment/Reason: hostile-stream safety, consistent with the existing OSC guards.

## Phased tasks

1. Baseline evidence (current drop behavior, existing OSC test coverage).
2. Marker model + public API (enum, `BufferLine` fields, `IBufferLine` projection, `Terminal` event, PublicAPI files).
3. OSC 133 parsing (`ShellIntegrationOscExtensions.cs`) + alt-screen guard.
4. Reflow/resize marker survival.
5. Tests (`Osc133ShellIntegrationTests.cs`): each marker, co-located A/B, exit codes (present/absent/invalid), malformed payloads, alt-screen ignore, scrollback trim + reflow survival, event payload.
6. Windows verification, Debian rig verification, evidence, commit per Tx, tag `v0.2.29`.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`
- Debian rig (`pwshdotnet@192.168.0.12`): same relevant `dotnet test` verification.

## Risks

- Marker loss/duplication through reflow and scrollback trimming (define + test).
- Public API growth (`IBufferLine` member additions break external implementers of that interface - check whether it is implemented outside the library; prefer a new property with a default implementation or a BufferCell-level accessor).
  Note: `IBufferLine` is a public interface; adding a member breaks external implementers. Mitigation: expose markers through `BufferCell` (struct property, source-compatible) or a separate query API on the buffer instead of `IBufferLine`.
- OSC payload parsing edge cases (empty parameters, `D;;`, huge values).
- Alt-screen vs normal-screen state confusion after buffer switches.

## Dependencies / handoff

- Depends on `v0.2.28` (already on `main`).
- No `CsSshClient.net` changes; host UI wiring is a separate project/version.

## Outcome / evidence

### T1 baseline (2026-12-23, Windows)

- OSC handlers registered in `InputHandler.cs`: `0/1/2` (title), `4/104` (palette), `10/11/12/110/111/112` (special colors), `52` (clipboard), `8` (hyperlink), plus no-op handlers for unsupported color targets. **No `133` handler**; unknown OSCs go to `parser.SetOscHandlerFallback` -> `terminal.Error("Unknown OSC code", ...)` (ignored unless logging).
- `BufferLine` has no marker/annotation fields (cells + `IsWrapped` only); `BufferCell` projects only `Attribute`, `Code`, `Width`.
- Host surface: `ITerminalDelegate` interface (breaking to extend) + `Terminal` events (`DataEmitted`, `BellEvent`, `LineFeedEvent`, `Scrolled`, `CursorStyleChanged`, `ClipboardWrite`, `ClipboardQuery`).
- Reflow: `ReflowNarrower` moves existing `BufferLine` objects and creates blank lines for splits; `ReflowWider` copies wrapped content into earlier lines and removes the tail rows (`ApplyNewLayout`).
- Alt screen: `BufferSet.Normal/Alt/Active` (public properties) swapped by `?1049` etc.
- No OSC 133 fixture in `Fixtures/XtermEscapeSequences`; conformance 76/76 passing before the change.

### T6 verification (Windows, 2026-12-23)

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **XtermSharp.Net.Tests Passed 153/153** (136 prior + 17 shell-integration tests), **Skia 16/16**, **Avalonia 122/122**, Failed 0 (net8.0 + net10.0 each).

### T7 verification (Debian Linux rig, 2026-12-23)

- Rig: `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), SSH via Windows OpenSSH agent; code at `bc6569a` transferred as git bundle and checked out as rig branch `verify-0.2.29` (rig restored to its prior detached HEAD `3920d67`, temp branch/bundle removed afterwards).
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **XtermSharp.Net.Tests Passed 153/153**, **Skia 16/16**, **Avalonia 122/122**, Failed 0 (net8.0 + net10.0 each).

### Completion

- T1-T7 done; Windows + Debian Linux rig verification green. Lightweight tag `v0.2.29` created on the final verified commit.
