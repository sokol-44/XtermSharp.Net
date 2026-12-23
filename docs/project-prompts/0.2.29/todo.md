# 0.2.29 - OSC 133 shell integration (todo)

## Scope

- Source work item: `20261221-1945-terminal-compatibility` (G9, scope extended 2026-12-23).
- **This source work item is the only scope of this version. No unrelated fixes/features.**

## Tasks

- [x] T1 Record baseline evidence: no `133` OSC handler; unknown-OSC fallback; no per-line markers; host surface (events + `ITerminalDelegate`); reflow/alt-screen paths. - recorded in `plan.md` (T1 baseline).
- [x] T2 Marker model + public API: `[Flags]` marker enum (prompt start/command start/output start/command end), `BufferLine` storage + exit code, host-visible projection (prefer `BufferCell` or buffer-level query over adding members to `IBufferLine`), `Terminal` event, `PublicAPI.*.txt` updates. - public `ShellIntegrationMarker` flags enum; `BufferLine.Markers`/`CommandExitCode` (copied by ctor/CopyFrom, merged on wider reflow); `BufferCell.Markers`/`CommandExitCode` (no `IBufferLine` change); `Terminal.ShellIntegrationMarked` event; `PublicAPI.Unshipped.txt` entries.
- [x] T3 OSC 133 parsing in `ShellIntegrationOscExtensions.cs` (`A/B/C/D/P`, extra params, exit code rules) + normal-buffer-only guard. - `OscShellIntegration` registered as OSC 133; 4096-char payload cap; `D[;exit]` with invariant parsing; alt-screen guard in `Terminal.MarkShellIntegration`.
- [x] T4 Reflow/resize survival semantics (marker stays on first split segment, never duplicated; scrollback trim keeps markers with lines). - narrower reflow keeps markers on the original line objects (new split segments blank, no duplication); wider reflow merges removed fragments' markers into the surviving first line (`BufferLine.MergeShellIntegrationFrom`); scrollback trim drops markers with their lines.
- [x] T5 Tests `tests/XtermSharp.Net.Tests/Osc133ShellIntegrationTests.cs`: each marker, co-located A/B, D with/without/invalid exit code, malformed payloads (`OSC 133`, empty, unknown letter, huge), alt-screen ignore, reflow/scroll survival, event payload. - 17 tests passing (net8.0+net10.0).
- [x] T6 Run verification on Windows and record exact outcomes. - conformance 76/76; full solution Tests 153/153, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [x] T7 Run same verification on Debian Linux rig (`pwshdotnet@192.168.0.12`) and record exact outcomes. - conformance 76/76; full solution Tests 153/153, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0).
- [x] T8 Record evidence in `plan.md`, commit per Tx, tag `v0.2.29` when final verification is green. - evidence recorded; tag `v0.2.29` created.

## Verification

- [x] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug --filter "FullyQualifiedName~XtermEscapeSequenceTests.EscapeSequence_MatchesXterm"` (Windows) - 76/76 net8.0+net10.0
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` (Windows) - Tests 153/153, Skia 16/16, Avalonia 122/122 per TF, 0 failed
- [x] Same relevant `dotnet test` verification on Debian Linux rig recorded - 76/76 conformance; Tests 153/153, Skia 16/16, Avalonia 122/122, 0 failed (net8.0+net10.0) at `bc6569a`

## Notes / evidence

- Baseline (2026-12-23): OSC handlers registered for 0/1/2/4/8/10/11/12/52/104/110/111/112 only; unknown OSCs hit `terminal.Error` fallback (ignored unless logging). `BufferLine` has no marker concept. `ITerminalDelegate` is a breaking-change interface; prefer additive events.
- Decisions recorded in `plan.md` (per-line marker flags, additive event API, alt-screen ignore, exit-code rules, parameter handling, reflow semantics, malformed input).
