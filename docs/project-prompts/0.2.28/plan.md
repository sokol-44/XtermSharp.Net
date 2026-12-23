# 0.2.28 - Styled & colored underlines (SGR 4:x, 58/59) (plan)

## Overview

Add underline styles (`SGR 4:0`-`4:5`: none, single, double, curly, dotted, dashed) and underline color (`SGR 58/59`) end to end: parser subparameters, attribute storage, SGR handling, renderer drawing, DECRQSS reporting, and tests. This is the largest attribute-model change since the packed-int representation was introduced.

## Source work item

- Workspace project: `20261221-1945-terminal-compatibility`, slice **G8** (scope extended 2026-12-23 after G0-G6).
- Related prior versions: 0.2.20-0.2.27 (G0-G7).

## Scope

**This source work item is the only scope of this version. No unrelated fixes/features.**

In scope:

- CSI subparam carriage for SGR.
- Underline style + underline color in the attribute model.
- `SGR 4:x`, `21`, `24`, `58;5;n`, `58;2;r;g;b`, `59`, `0` interactions.
- Skia renderer drawing (Avalonia renders through it).
- `ToSGR`/DECRQSS `m`.
- Tests + Windows/Debian rig verification.

Out of scope:

- Other SGR extensions (blink styles, overline, ideogram, font selection 10-19, RGB-exact color storage).
- G7/G9 slices (DEC 2026, OSC 133), inline graphics, Kitty keyboard, DEC 2027.
- Public API redesign beyond what this feature forces.
- Fixture `.in`/`.text` edits.

## Architecture / current behavior

- Attributes are a packed `int` (`CharData.Attribute`): `flags << 18 | fg << 9 | bg`; fg/bg are 9-bit palette indices (`0x1ff` = default). `FLAGS` occupies bits 18-25. No spare bits for a 3-bit style + 9-bit underline color.
- `InputHandler.CharAttributes` keeps local `flags/fg/bg`, then writes `terminal.CurAttr = ((int)flags << 18) | (fg << 9) | bg`.
- `EscapeSequenceParser` maps CSI `:` to `CsiIgnore`; `CsiHandler(int[] parameters, string collect)` has 45 registrations.
- `SkiaTerminalRenderer` unpacks the attribute (`>> 18`, `>> 9`, `& 0x1ff`) in two places and draws one underline line.
- `BufferCell.Attribute` is public `int`; `PublicAPI.*.txt` baselines are enforced by analyzers.

## Design decisions

1. **Subparam carriage** - extend the parser to track CSI subparameters separately and expose them to handlers without breaking the 45 existing registrations.
   Options: (a) change the `CsiHandler` delegate to a `Params` struct holding values + subvalues; (b) keep `int[] parameters` and expose subparams via a parser property during dispatch; (c) encode subparams in the same int with a high-bit marker.
   Comment/Reason: recommend (a) with a compatibility overload: add `SetCsiHandler(char, Action<int[], int[][], string>)`-style overload (or a `Params` type with `Values`/`SubValues`) while the existing overload wraps and passes only base values. Only the SGR registration uses the new overload. Parser keeps `List<int>` for base values and lazily collects per-parameter subvalue lists (no allocation when `:` never appears - important for hostile-stream performance).

2. **Attribute representation** - widen the packed attribute to 64-bit (`long`) with underline style in bits 32-34 and underline color in bits 35-43.
   Options: (a) `long` everywhere; (b) `CharData` keeps `int` base plus extra fields; (c) side table keyed by attribute id.
   Comment/Reason: recommend (a) - single source of truth, same packing logic, ~56 usages in 11 files are mechanical. Cost: cell memory grows (document the struct size before/after; note in evidence). (b) has the same memory cost with more duplicated logic; (c) adds indirection/GC and lifetime problems for per-cell attributes.

3. **Public API for the widened attribute** - add new public surface instead of silently changing `BufferCell.Attribute`.
   Options: (a) breaking change `int` -> `long`; (b) keep `Attribute` and add `ExtendedAttribute`/`UnderlineStyle`/`UnderlineColor` properties; (c) mark `Attribute` obsolete in favor of new members.
   Comment/Reason: recommend (b): exposes the new fields additively and keeps `Attribute` as the legacy base bits for compatibility; document that `Attribute` does not include style/color. Update `PublicAPI.Unshipped.txt`. Decide final shape during implementation (0.x allows breaking changes, but additive is cheaper for consumers).

4. **`SGR 21` semantics** - treat `21` as double underline (ECMA-48/xterm convention) while keeping `24` as full underline off.
   Comment/Reason: `21` is ambiguous historically (bold off in some terminals); xterm maps it to doubly-underlined, which is what nvim/tmux ecosystems expect. Bare `4` stays single underline.

5. **Underline color model** - reuse the 9-bit palette index scheme (truecolor quantized via `MatchColor`), default = `0x1ff`.
   Comment/Reason: consistent with fg/bg; renderer resolves via the same palette path. `24` turns underline off but keeps the stored underline color (xterm-compatible); `59` resets the color; `0` resets both.

6. **Extended-color colon forms** - `38:5:n` / `38:2:r:g:b` (and 48/58) colon form is accepted while touching subparams.
   Comment/Reason: once `:` is carried, the comma/semicolon and colon forms can share the same helper; low extra cost. If it expands risk, keep only `4:x` + `58` in this version and record the rest as follow-up.

7. **Renderer styles** - single: 1px line (unchanged); double: two lines; curly: sine path; dotted/dashed: dash path effects; color = underline color when set, else fg.
   Comment/Reason: all drawn in `SkiaTerminalRenderer` so the Avalonia control inherits it. Visual invariants (line count, path bounds, color) are testable in `XtermSharp.Net.Skia.Tests`.

## Phased tasks

1. Baseline evidence: confirm current behavior (`4`/`24` only; `4:3` ignored by parser; renderer single line).
2. Parser: subparam collection + dispatch access + compatibility overload; unit tests for `4:3` reaching SGR and non-SGR sequences staying safe.
3. Attribute model: widen to `long` (or selected option), update all packing/unpacking sites, `DefaultAttr`, `ToSGR`, `BufferCell`, `PublicAPI`.
4. SGR handling: `4:x`, `21`, `24`, `58/59`, `0`, truncation guards, colon forms.
5. Renderer: style + color drawing in `SkiaTerminalRenderer`.
6. Tests: `StyledUnderlineTests` + Skia renderer assertions.
7. Verify on Windows, then Debian Linux rig; record evidence.
8. Commit per Tx; tag `v0.2.28` when final verification is green.

## Verification commands

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`
- `dotnet test XtermSharp.Net.slnx -c Debug`
- Debian rig (`pwshdotnet@192.168.0.12`): same relevant `dotnet test` verification.

## Risks

- Parser subparam change can affect other CSI sequences (must stay byte-safe for `CSI 1;2:3 H`-style input).
- Attribute widening touches every cell path (memory, equality, reflow, renderer, diagnostics snapshots).
- Public API change (`BufferCell.Attribute`).
- Renderer style quality (curly amplitude, dash phase) needs visual invariants to avoid regressions.

## Dependencies / handoff

- Depends on `v0.2.27` (already on `main`).
- Independent of G9 (OSC 133); no `CsSshClient.net` changes.

## Outcome / evidence

### T1 baseline (2026-12-23, Windows)

- `CharData.Attribute` is `int`; packing `flags << 18 | fg << 9 | bg` (fg/bg 9 bits, flags bits 18-25) - 27 of 32 bits used, no room for style (3 bits) + underline color (9 bits).
- `InputHandler.CharAttributes(int[] pars)` handles only `4` (set `FLAGS.UNDERLINE`) and `24` (clear); no `4:x`, `21`, `58`, `59`, no colon-form colors.
- `EscapeSequenceParser`: CSI `:` is mapped to `CsiIgnore` (both `CsiEntry` and `CsiParam`), so `CSI 4:3 m` is discarded before SGR dispatch; `ParserAction.Param` computes `pars[last] * 10 + code - 48`, so `:` cannot be passed through unchanged. `CsiHandler` delegate: `(int[] parameters, string collect)`; 45 registrations in `InputHandler.cs`.
- `SkiaTerminalRenderer.DrawGlyphRun` unpacks `(FLAGS)(attribute >> 18)`, `(attribute >> 9) & 0x1FF`, `attribute & 0x1FF`; underline is a single 1px line at `baselineY + 2` (no style/color). `XtermSharp.Net.Avalonia` renders through `XtermSharp.Net.Skia`.
- `CharacterAttribute.ToSGR(int attribute)` reports only `;4` for underline; used by DECRQSS `m`.
- `BufferCell.Attribute` is public `int` with documented packing; `PublicAPI.*.txt` enforced (RS0016/RS0017).
- `EscapeSequenceParser` is `internal` (no public API baseline impact); `InternalsVisibleTo` covers Skia/Avalonia/Tests.

### T3 model outcome

- `CharData.Attribute`, `Terminal.CurAttr`, `Buffer.SavedAttr`, `Terminal.EraseAttr()` and `Buffer.GetBlankLine`/`FillViewportRows` are now `long`. Layout: legacy low 32 bits unchanged (flags 18-25 incl. protected bit 26, fg 9-17, bg 0-8), underline style at bits 32-34, underline color at bits 35-43.
- `CharacterAttribute.ToSGR(long)` reports `4:<style>` (when not single) and `58;5;<index>`; DECRQSS `m` unchanged (passes `CurAttr`).
- Public API: `Terminal.CurAttr` type changed `int` -> `long` (RS0017/RS0016 handled: `*REMOVED*...CurAttr -> int` + new `-> long` in Unshipped) - documented breaking change, pre-1.0. `BufferCell.Attribute` stays `int` (legacy) with new `UnderlineStyle`/`UnderlineColorIndex` properties and the new public `UnderlineStyle` enum.
- Struct sizes: `CharData` 16 -> 24 bytes, `BufferCell` 12 -> 16 bytes.

### T8 verification (Windows, 2026-12-23)

- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0).
- `dotnet test XtermSharp.Net.slnx -c Debug`: **XtermSharp.Net.Tests Passed 136/136** (117 prior + 19 styled-underline/parser-subparam tests), **Skia 16/16**, **Avalonia 122/122**, Failed 0 (net8.0 + net10.0 each).
- One pre-existing Avalonia assertion needed adaptation to the new layout (`TerminalBridgeTests` asserted `Attribute >> 18 == 0`; masked to `& 0xff` because underline color now lives above bit 31) - test-only change, same behavior asserted.
- Re-run after committing the `DefaultAttr` underline-color sentinel (2026-12-23, clean tree): same results - conformance **76/76**, Tests **136/136**, Skia **16/16**, Avalonia **122/122**, 0 failed (net8.0 + net10.0).

### T9 verification (Debian Linux rig, 2026-12-23)

- Rig: `pwshdotnet@192.168.0.12` (Debian 13, .NET SDK 10.0.404), SSH via Windows OpenSSH agent; code transferred as git bundle and checked out as rig branch `verify-0.2.28` (rig restored to its prior detached HEAD `3920d67`, temp branch/bundle removed afterwards).
- First rig run (at `907bef0`) exposed a real gap: the `DefaultAttr` underline-color sentinel fix was still uncommitted locally, so the rig ran without it - `Sgr0_ResetsStyleAndColor` and `UnderlineStyles_DrawDistinctInk` failed (underline color resolved to `0` = palette black instead of "unset"). Diagnosed by rendering a cell on the rig and logging the resolved underline color (`style=Single color=#ff000000`).
- Fix committed (`2941e0d`): `CharData.DefaultAttr`/`InvertedAttr` include `DefaultUnderlineColor` at the underline-color field.
- Final rig run at `2941e0d`:
  - `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"`: **Passed 76/76, Failed 0** (net8.0 + net10.0).
  - `dotnet test XtermSharp.Net.slnx -c Debug`: **Tests Passed 136/136**, **Skia 16/16**, **Avalonia 122/122**, Failed 0 (net8.0 + net10.0 each).

### Completion

- T1-T9 done; Windows + Debian Linux rig verification green. Lightweight tag `v0.2.28` created on the final verified commit.
