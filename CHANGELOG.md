# Changelog

All notable changes to this project are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).
Versions are produced from Git tags (`v<major>.<minor>.<patch>`) by MinVer; the
changelog is curated per release.

## [Unreleased]

### Changed

- 0.2.46 SonarQube Cloud CI (no product behavior change): added additive `sonar-analysis` job to `.github/workflows/ci.yml` (windows-latest, secretless OIDC via `SonarSource/sonarqube-auth-action`, pinned `dotnet-sonarscanner` 12.2.0, Release build, `-f net10.0` + explicit WinForms tests, Coverlet Cobertura + TRX import, `sonar.qualitygate.wait=true`); existing `build-test` matrix unchanged. Automatic Analysis disabled for `sokol-44_XtermSharp.Net` before first CI scanner run.
- 0.2.45 WinForms test parity: CI and release workflows now run `tests/XtermSharp.Net.WinForms.Tests` explicitly on Windows (the shared `-f net10.0` filter skips the Windows-only TFM); the release `pack`/`publish` flow is gated on a Windows WinForms test job while Linux pack/publish stays unchanged.
- 0.2.45 test file naming: Avalonia glyph render tests renamed to `GlyphRenderTests.Avalonia.cs`; WinForms equivalents live in `GlyphRenderTests.WinForms.cs`.
- Breaking namespace move: `TerminalBridge` and `SearchMatchInfo` moved from `XtermSharp.Net.Avalonia.Bridge` to the core library (`XtermSharp.Net.Bridge`, `XtermSharp.Net` package). Update `using XtermSharp.Net.Avalonia.Bridge;` to `using XtermSharp.Net.Bridge;`; Avalonia package compatibility suppressions cover the old namespace.
- 0.2.44 WinForms frontend (`XtermSharp.Net.WinForms`, `net10.0-windows10.0.19041.0`): direct `TerminalControl` over the shared core `TerminalBridge` and `XtermSharp.Net.Skia` renderer on a software `SKControl`; dirty-flag 16 ms repaint timer, resize/DPI cell metrics, cursor blink/focus reporting, WinForms key mapper, mouse wheel/selection reporting, clipboard copy/paste/select-all with selection auto-copy, and IMM32 committed-text IME handling (`GCS_RESULTSTR`; inline preedit overlay documented as follow-up).
- 0.2.43 doc-comments completeness (no product behavior change): audited/fixed XML documentation comments across `src/`, `tests/`, and `tools/` C# files per the C# documentation comments spec; enabled CS1591 and selected Roslynator doc-comment rules (RCS1138/RCS1139 as warnings; RCS1140/RCS1141/RCS1142/RCS1181 as suggestions) and fixed malformed existing XML comments uncovered by enforcement.

- XS-01 (0.2.34, refactor-only): extracted shared scroll-region bounds/row cell-operation helpers in `Terminal.cs` for `InsertColumn`/`DeleteColumn`/`ScrollLeft`/`ScrollRight` to remove duplicated guard/loop code (behavior preserved).
- XS-02 (0.2.35, refactor-only): extracted `TryWrapToNextLineForRepeat` from `InputHandler.RepeatPrecedingCharacter` to reduce wrap/advance control flow nesting (behavior preserved; `CharAttributes` unchanged, already uses `TryReadExtendedColor`).
- XS-03 (0.2.36, refactor-only): extracted `ResetAllCharsetsToDefault` in `TerminalModeSetExtensions` to remove duplicated DECSET/DECRESET case-2 charset reset blocks (behavior preserved; no mode-logic unification where side-effect order differs).
- XS-04 (0.2.37, refactor-only): extracted `ClearStaleCells` (ReflowNarrower) and `CountTrailingEmptyWrappedLines` (ReflowWider) as small behavior-preserving helpers (no algorithm changes).
- XS-05 (0.2.38, refactor-only): extracted `TryAccumulateCsiParamDigit` from `EscapeSequenceParser.Parse` as one tiny behavior-preserving helper (no parser state-machine/table changes).
- XS-06 (0.2.39, refactor-only): extracted `DrawSearchHighlights` from `SkiaTerminalRenderer.Render` (behavior-preserving; existing Skia/Avalonia tests used as visual guard).
- 0.2.40 guardrails (no product behavior change): added `tools/quality-report.ps1` and `tools/quality-gate.ps1` (lizard/jscpd complexity+duplication budget gate), wired `quality-report`/`quality-gate` into `tools/dev.ps1`, and documented guardrails in `docs/development/quality-guardrails.md`.
- 0.2.41 security guardrails (no product behavior change): extended `tools/dev.ps1 check-security` with primary dev-time bad-security-choice detection (DevSkim insecure-pattern scan; Semgrep `p/csharp` SAST; Opengrep `--config auto --taint-intrafile` SAST) while keeping NuGet/gitleaks/OSV as secondary checks. Added reviewed DevSkim suppressions/config for false positives (font metadata/manual-review noise) and `docs/development/security-guardrails.md`.
- 0.2.42 dev-tooling consolidation (no product behavior change): `tools/dev.ps1` now uses a single alphabetically sorted command catalog with `<command> help` and friendly unknown-command/switch errors; `tools/quality-report.ps1` and `tools/quality-gate.ps1` moved into `tools/dev-lib/` as in-process command modules (shared helpers in `tools/dev-lib/common.ps1`), with root-level scripts retired; `dev.ps1 check` runs `quality-gate` and `quality-report` with soft-fail SKIP when `lizard`/`jscpd` are unavailable (real budget violations still fail); fixed quality-gate jscpd percentage parsing for current report schema.

### Fixed

- Fixed the `Fuzz (nightly seed replay)` workflow build failure (`194` `IDE0055` formatting errors) by converting tab indentation to spaces in `tools/XtermSharp.Net.Fuzz/Program.cs` and `TerminalTarget.cs` (whitespace-only).
- Extended the Linux CI formatting gate and `tools/dev.ps1 format` to explicitly verify the standalone Fuzz harness, which is outside `XtermSharp.Net.slnx`.

### Security

- Added `docs/security/threat-model.md` and 0.2.32 security checklist findings (trust boundaries, STRIDE, residual risks).
- OSC 8 hyperlinks now accept only absolute `http`/`https` URIs; unsafe/malformed schemes are rejected (defense-in-depth; library does not launch URIs).
- Unknown OSC diagnostics no longer include raw payload content when `EnableLogging` is enabled (payload length only).
- Added `System.Security.SecureString` to `BannedSymbols.txt` and key-material ignore patterns to `.gitignore`.
- Added `tools/dev.ps1 check-security` (NuGet vulnerability audit + optional gitleaks/OSV, skip when absent).

### Added

- 0.2.45 WinForms test suite parity: duplicated bridge/search/selection tests; added STA harness (`WinFormsTestHelper`), control resize/font/DPI/input/focus/dirty, clipboard/paste/copy/select-all and mouse wheel/selection/auto-copy/right-click/reporting tests; added WinForms glyph pixel render tests (`GlyphRenderTests.WinForms.cs`) and color/resize render parity tests (`ColorRenderTests`, `ResizeRenderTests`). Added a minimal internal WinForms `TerminalControl` render-frame seam for deterministic pixel tests (no public API change).
- `XtermSharp.Net.WinForms` package plus README/architecture/library-usage documentation and compatibility notes for the WinForms control and IMM32 IME MVP.
- `samples/XtermSharp.Net.WinForms.Demo`: minimal WinForms host attaching an in-process echo transport (no SSH, no PTY).
- `tests/XtermSharp.Net.WinForms.Tests`: unit tests for the WinForms key mapper and IMM32 composition-string parser helper.
- `XtermSharp.Net.Avalonia` now ships the four terminal faces as Avalonia
  resources (`Assets/*.ttf`) and registers them automatically, so a host that
  drops `TerminalControl` into a window needs no font setup. Licenses ride along
  in the package under `licenses/`.
- Parameterless `TerminalControl` constructor plus a public `Bridge` property, so
  the control can be declared in XAML and wired afterwards
  (`Terminal.Bridge.Attach(transport)`).
- `tests/XtermSharp.Net.Avalonia.Tests` (95 tests on `net8.0` and `net10.0`):
  headless Skia glyph/colour pixel tests, control geometry, clipboard paste/copy,
  bridge feed/resize/dirty/search contracts, selection clamping and the keymapper
  sequence table.
- `samples/XtermSharp.Net.Avalonia.Demo`: minimal `Avalonia.Desktop` host that
  attaches an in-process echo transport (no SSH, no PTY).
- `docs/`: `architecture.md` (packages, data flow, threading, API boundary),
  `terminal-compatibility.md` (sequence/report matrix, default options, security
  posture, gaps), `history-import.md` (upstream SHA, splice recipe, verification
  evidence) and `vttest.md` (vttest procedure and score sheet, measurement
  pending).

## [0.1.0] — first public release (in preparation)

The first release of XtermSharp.Net as a standalone, MIT-licensed repository.
It extracts the terminal engine and the Avalonia control that lived inside
`CsSshClient.net` into two NuGet packages, while preserving the upstream Git
lineage described in `NOTICE`.

### Added

- `XtermSharp.Net` — headless, UI-agnostic terminal engine: `Terminal`,
  `TerminalOptions`, `ITerminalDelegate`/`TerminalDelegate`, the read-only
  `ITerminalBuffer`/`IBufferLine`/`BufferCell` view over the buffer and
  scrollback model, `SearchService`, `SelectionService`, and text export.
- `XtermSharp.Net.Avalonia` — Avalonia 12.1.6 control layer: `TerminalControl`,
  `TerminalBridge`, `KeyMapper`, and the bundled terminal fonts.
- Host contracts `ITerminalTransport` (inbound bytes, send, resize) and `ITerminalOutputSink`
  (outbound reply bytes), so the UI packages never depend on a concrete SSH/PTY client.
- Multi-targeting for `net8.0` (LTS) and `net10.0`.
- Public/`internal` API boundary with `PublicAPI.*.txt` and `InternalAPI.*.txt`
  tracking plus `EnablePackageValidation`.
- Conformance, robustness and fuzz-regression test suites, including the
  xterm.js escape-sequence fixtures.
- Standalone SharpFuzz harness for the terminal parser.
- GitHub Actions CI and a tag-driven NuGet release workflow.
- Documentation: architecture, terminal compatibility matrix, vttest record and
  the upstream import history (`docs/`).

### Changed

- Project files migrated to SDK style with central package management,
  deterministic builds, nullable annotations for newly authored code and
  warnings-as-errors.
- Namespace, assembly and package identity normalized to `XtermSharp.Net` and
  `XtermSharp.Net.Avalonia`.
- The Avalonia bridge now depends on library-owned transport contracts instead
  of `CsSshClient.Core`.

### Fixed

- Terminal engine defects found by fuzzing and rig testing while the code lived
  in `CsSshClient.net` (parser bounds, repeat-character amplification, oversized
  parameter counts, colour matching on truecolor SGR, and related hardening).
  Each fix retains its regression test.

### Attribution

- Engine source derived from `migueldeicaza/XtermSharp` (MIT) at
  `1bed529cd20748ef9da43753e8dd553f65fc5582`, itself a port of
  `xtermjs/xterm.js` (MIT). See `NOTICE` and `LICENSE`.

[Unreleased]: https://github.com/sokol-44/XtermSharp.Net/commits/main
[0.1.0]: https://github.com/sokol-44/XtermSharp.Net/releases/tag/v0.1.0








