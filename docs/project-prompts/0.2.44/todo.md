# 0.2.44 todo - XtermSharp.Net direct WinForms bridge

## Source

- Source work item: workspace project `docs/projects/20261229-2038-xtermsharp-winforms-direct-bridge/` (2026-12-29, updated 2026-12-29).
- **This source work item is the only scope of this version (no unrelated fixes/features).**

## Phase 0 - Planning (completed in this session)

- [x] Inspect existing Avalonia/Skia/core seams (`TerminalBridge`, `TerminalControl`, `KeyMapper`, `SkiaTerminalRenderer`, `ITerminalTransport`, Avalonia demo sample).
- [x] Do MCP research (Microsoft Learn + Context7) for SkiaSharp WinForms (`SKControl`/`SKGLControl`) and WinForms IME (`WM_IME_*`).
- [x] Add sample scope to workspace project doc: simple demo in `XtermSharp.Net/samples`.
- [x] Create self-contained version prompt structure in `XtermSharp.Net/docs/project-prompts/0.2.44/`.
- [x] Record decisions: TFM `net10.0-windows`, IMM32 + software `SKControl`, bridge clean move to core `XtermSharp.Net.Bridge`, WinForms mirrors Avalonia minimum surface.

## Phase 1 - Project scaffold

- [x] T1: Move `TerminalBridge`/`SearchMatchInfo` to core `src/XtermSharp.Net/Bridge/` (`namespace XtermSharp.Net.Bridge`) and update Avalonia references/usings (clean move, no new DLL).
- [x] T2: Add `src/XtermSharp.Net.WinForms/XtermSharp.Net.WinForms.csproj` (`net10.0-windows`, refs to core/Skia/fonts, `SkiaSharp.Views.WindowsForms` 3.119.4, XML docs/package metadata).
- [x] T3: Add `XtermSharp.Net.WinForms` to `XtermSharp.Net.slnx`; add minimal `TerminalControl` skeleton and namespace/layout.

## Phase 2 - Rendering + bridge wiring

- [x] T4: Implement `SKControl` paint path using `SkiaTerminalRenderer.Render` + `TerminalRenderSnapshot`; hold terminal lock during render.
- [x] T5: Add dirty/invalidate flow (timer or event marshal) with idle-low-CPU behavior.
- [x] T6: Implement resize/DPI -> cell metrics -> terminal/transport resize.
- [x] T7: Implement focus/cursor blink handling.

## Phase 3 - Input + clipboard + mouse MVP

- [x] T8: Implement WinForms key mapper (arrows/home/end/F-keys/modifiers/Ctrl/Alt; keypad/DECCKM where applicable).
- [ ] T9: Wire key/char input path without duplicate sends (`KeyDown`/`WM_CHAR`/IME ordering).
- [ ] T10: Implement mouse wheel scrollback + basic click/drag selection MVP.
- [ ] T11: Implement clipboard copy/paste shortcuts and selection auto-copy behavior (per decision).

## Phase 4 - IME committed text MVP

- [ ] T12: Handle `WM_IME_STARTCOMPOSITION`/`WM_IME_COMPOSITION`/`WM_IME_ENDCOMPOSITION` via **IMM32** (`ImmGetContext`/`ImmGetCompositionStringW`/`ImmSetCompositionWindow`); send committed `GCS_RESULTSTR` as UTF-8.
- [ ] T13: Guard against duplicate IME/result + `WM_CHAR` input per Q1 answer guidance; document preedit overlay as follow-up.

## Phase 5 - Sample demo (required)

- [ ] T14: Add `samples/XtermSharp.Net.WinForms.Demo/XtermSharp.Net.WinForms.Demo.csproj` (WinExe, `net10.0-windows`, project ref to `XtermSharp.Net.WinForms`).
- [ ] T15: Implement simple echo transport + `MainForm` hosting `TerminalControl` (no SSH/PTY), mirroring Avalonia demo behavior.
- [ ] T16: Add sample to `XtermSharp.Net.slnx` and verify manual smoke.

## Phase 6 - Tests/docs/verification/release

- [ ] T17: Add unit tests for WinForms key mapper / IME result extraction helper (Windows-gated as needed).
- [ ] T18: Update docs (`README.md`, sample notes, changelog entries as needed) and record verification outcomes.
- [ ] T19: Run required verification (`build`, `test`, `format`, `dev.ps1 lint` if applicable). Fix failures and rerun until green.
- [ ] T20: Confirm final scope compliance (only this work item) and create lightweight tag `v0.2.44` on the last task commit after final verification is green (unless user explicitly directed otherwise).

## Notes / follow-ups

- IME preedit overlay is a known follow-up/risk, not a silent omission.
- `SKGLControl` GPU host is follow-up only.
- Bridge reuse/extraction decision is decided (Q4): clean move to core `XtermSharp.Net.Bridge`.