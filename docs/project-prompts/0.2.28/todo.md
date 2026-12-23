# 0.2.28 - Styled & colored underlines (SGR 4:x, 58/59) (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G8, scope extended 2026-12-23).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Record baseline evidence: current `4`/`24`-only behavior; `CSI 4:3 m` discarded by parser; renderer single 1px underline; packed `int` attribute layout. - recorded in `plan.md` (T1 baseline).
- [x] T2 Parser subparam support: collect CSI subparameters, expose to dispatch, add compatibility overload so the 45 existing `CsiHandler` registrations are untouched; tests prove `4:3` reaches SGR and non-SGR `:` sequences stay safe. - `EscapeSequenceParser.cs`: `ParserAction.SubParam`, `CsiHandlerEx` delegate + `SetCsiHandlerEx`, `_subPars`/`_inSubParam` state (aligned with `_pars`, reset on clear paths). `CsiSubParamTests` 3 tests passing; conformance still 76/76.
- [x] T3 Attribute model: widen packed attribute to carry underline style + color (record struct size before/after); update all packing/unpacking sites, `CharData.DefaultAttr`, `BufferCell`, `PublicAPI.*.txt`. - `CharData.Attribute`/`Terminal.CurAttr`/`SavedAttr`/`EraseAttr`/`GetBlankLine` now `long` (layout: legacy low 32 bits, underline style bits 32-34, underline color bits 35-43). `CharacterAttribute` helpers (`GetUnderlineStyle`, `GetUnderlineColorIndex`, `WithUnderlineStyle`, `WithUnderlineColorIndex`). New public `UnderlineStyle` enum; `BufferCell.Attribute` stays `int` (legacy) + new `UnderlineStyle`/`UnderlineColorIndex` properties. Struct size: `CharData` 16 -> 24 bytes, `BufferCell` 12 -> 16 bytes. PublicAPI: `CurAttr -> int` removed, `-> long` added (documented breaking change, pre-1.0). Full solution green (Tests 117/117, Skia 14/14, Avalonia 122/122 per TF).
- [x] T4 SGR handling: `4:0`-`4:5`, bare `4`, `21`, `24`, `58;5;n`, `58;2;r;g;b`, `59`, `0`; truncation guards; colon forms per plan decision 6. - `InputHandler.CharAttributes(int[] pars, int[][] subs)` + `TryReadExtendedColor` (shared by 38/48/58, semicolon and ':' forms, kept truncation guards). SGR registered via `SetCsiHandlerEx`. Existing suite still green (117/117 net8.0+net10.0).
- [x] T5 Renderer: single/double/curly/dotted/dashed + underline color in `SkiaTerminalRenderer`. - `DrawUnderline`/`DrawDashedUnderline` in `SkiaTerminalRenderer.cs` (double = 2 lines, curly = sine path, dotted/dashed = dash path effects, color from `SGR 58` else fg). Avalonia control inherits via its `XtermSharp.Net.Skia` reference.
- [x] T6 Tests: `tests/XtermSharp.Net.Tests/StyledUnderlineTests.cs` (parse/attr/round-trip/reset) + Skia renderer assertions (line count, path bounds, color). - 18 engine tests (styles via `4:x`, `21`, `24`, `58/59`, colon forms, `0` reset, legacy bits, truncation) + 2 Skia tests (style ink signatures incl. double-row/curly oscillation/dotted<dashed<single; `58` color resolution). Passing: Tests 135/135, Skia 16/16 (net8.0+net10.0).
- [x] T7 Update `CharacterAttribute.ToSGR` / DECRQSS `m` reporting for style + underline color. - `ToSGR(long)` emits `4:<style>` (when > single) and `58;5;<index>`; DECRQSS `m` passes `terminal.CurAttr` unchanged. Locked by `Decrqss_ReportsUnderlineStyleAndColor`.
- [x] T8 Run verification on Windows and record exact outcomes. - conformance 76/76; full solution Tests 136/136, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [x] T9 Run same verification on Debian Linux rig (`pwshdotnet@192.168.0.12`) and record exact outcomes. - first run exposed the uncommitted `DefaultAttr` sentinel (fixed in `2941e0d`); final run: conformance 76/76, Tests 136/136, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [x] T10 Record evidence in `plan.md`, commit per Tx, tag `v0.2.28` when final verification is green. - evidence recorded; tag `v0.2.28` created.

## Verification

- [x] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (Windows) - 76/76 net8.0+net10.0
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) - Tests 136/136, Skia 16/16, Avalonia 122/122 per TF, 0 failed
- [x] Same relevant `dotnet test` verification on Debian Linux rig recorded - 76/76 conformance; Tests 136/136, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0) at `2941e0d`

## Notes / evidence

- Baseline (2026-12-23): `CharData.Attribute` is `int` (`flags << 18 | fg << 9 | bg`); `InputHandler.CharAttributes` handles only `4`/`24` for underline; `EscapeSequenceParser` maps CSI `:` to `CsiIgnore`; `SkiaTerminalRenderer` draws one underline line; `BufferCell.Attribute` is public `int`.
- Decisions recorded in `plan.md` (subparam carriage, attribute widening, public API shape, `21` semantics, color model, colon forms, renderer styles).
