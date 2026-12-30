# 0.2.44 plan - XtermSharp.Net direct WinForms bridge

## Overview

Plan a new WinForms frontend for `XtermSharp.Net` that renders the existing terminal engine through the existing Skia renderer, without Avalonia embedding. The plan includes a simple in-process echo demo sample under `XtermSharp.Net/samples`.

## Source

- Source work item: workspace project `docs/projects/20261229-2038-xtermsharp-winforms-direct-bridge/` (2026-12-29), planning continued 2026-12-29.
- MCP research used for planning: Microsoft Learn (`SKControl` / `SKGLControl` API refs, WinForms IME `WM_IME_*` docs) and Context7 `/dotnet/skiasharp` docs.
- Local code baseline: `src/XtermSharp.Net` (core/`ITerminalTransport`), `src/XtermSharp.Net.Skia` (`SkiaTerminalRenderer`, `TerminalRenderSnapshot`), `src/XtermSharp.Net.Avalonia` (`TerminalControl`, `TerminalBridge`, `KeyMapper` as reference), `samples/XtermSharp.Net.Avalonia.Demo`.

## Scope (this version only)

**This source work item is the only scope of this version (no unrelated fixes/features).**

In scope:
- New `XtermSharp.Net.WinForms` frontend project/package (Windows-only).
- WinForms `TerminalControl` MVP over core + Skia renderer.
- IME committed-text MVP path (`WM_IME_COMPOSITION` result handling) + explicit preedit follow-up note.
- Simple sample demo in `XtermSharp.Net/samples/XtermSharp.Net.WinForms.Demo` (echo transport, no SSH/PTY).
- Tests/docs/verification for the new frontend.

Out of scope:
- Changes to Avalonia frontend behavior.
- SSH/PTY integration, mRemoteNG plugin work, CsSshClient.net changes.
- GPU `SKGLControl` MVP requirement.
- Full IME preedit overlay / full parity closure beyond MVP checklist.

## Architecture / design notes

- **Reuse core + renderer:** use `Terminal` + `ITerminalTransport` + `SkiaTerminalRenderer.Render(SKCanvas, Terminal, TerminalRenderSnapshot)`. Do not fork terminal engine logic.
- **Bridge reuse (decided):** move `TerminalBridge` + `SearchMatchInfo` from `XtermSharp.Net.Avalonia.Bridge` to core `src/XtermSharp.Net/Bridge/` (`namespace XtermSharp.Net.Bridge`) as a clean move (no new DLL). Update Avalonia usings/tests/compat notes; WinForms uses the same core bridge.
- **Paint host (decided):** use software `SKControl` (`SkiaSharp.Views.WindowsForms`, namespace `SkiaSharp.Views.Desktop`) for MVP. Paint in `OnPaintSurface`; call `base.OnPaintSurface(e)`; invalidate via `Invalidate()`. No `SKGLControl` in MVP.
- **Threading:** transport `DataReceived` may be background-thread. Marshal dirty/invalidate to UI thread (`BeginInvoke`/`ISynchronizeInvoke`). Hold `TerminalBridge.AcquireLock()` while rendering and while reading engine state for snapshot.
- **Input:** split into keydown (control keys) + char/IME committed text. Avoid double-send. Map WinForms `Keys`/modifiers to VT sequences (reference `Avalonia.Input.KeyMapper` behavior, but implement WinForms-specific mapper).
- **IME (decided):** use **IMM32** (`ImmGetContext`/`ImmGetCompositionStringW`/`ImmSetCompositionWindow`, `GCS_RESULTSTR` handling) with software `SKControl` (simpler/more compatible path selected after Q1 answer review). Handle `WM_IME_STARTCOMPOSITION`/`WM_IME_COMPOSITION`/`WM_IME_ENDCOMPOSITION`; on `GCS_RESULTSTR` read committed UTF-16 text and send UTF-8 bytes. Defer preedit overlay but keep composition messages from breaking input; follow Q1 answer race/dedupe guidance.
- **DPI/resize:** compute cols/rows from `SKControl.CanvasSize`/client size and renderer cell metrics; call bridge resize + transport resize on size/DPI changes.
- **Sample:** mirror Avalonia demo structure: simple `Form` hosting control, local echo transport implementing `ITerminalTransport`, attach on load, stop on close.

## Risks

- IME/CJK composition parity (highest): `WM_IME_COMPOSITION` handling can conflict with `WM_CHAR`/keydown flow.
- Key mapping parity: WinForms key model differs from Avalonia; Ctrl/Alt/AltGr/dead keys need careful tests.
- Focus/selection behavior differences in WinForms hosting model.
- DPI/per-monitor scaling mismatch between cell metrics and control size.
- Windows-only WinForms packaging/TFM (`net10.0-windows`, decided) affects consumer reach; revisit multi-targeting only if needed.

## Phased tasks / checkpoints

### Phase 0 - Planning (this session)
- [x] Inspect local Avalonia/Skia/core seams.
- [x] Collect MCP research (Microsoft Learn SKControl/SKGLControl + WM_IME_*; Context7 SkiaSharp).
- [x] Add sample scope to workspace project doc.
- [x] Create self-contained XtermSharp.Net version prompt structure.

### Phase 1 - Project scaffold
- [ ] Add `src/XtermSharp.Net.WinForms/XtermSharp.Net.WinForms.csproj` (`net10.0-windows`, package metadata, refs to core+Skia+fonts; pin `SkiaSharp.Views.WindowsForms` 3.119.4).
- [ ] Add project to `XtermSharp.Net.slnx`.
- [ ] Add minimal public control skeleton + XML docs.

### Phase 2 - Rendering + bridge wiring
- [ ] Implement `TerminalControl` (`SKControl`) paint path: build `TerminalRenderSnapshot`, lock bridge, call `SkiaTerminalRenderer.Render`.
- [ ] Add invalidate/dirty timer or event-driven invalidation (idle-low-CPU).
- [ ] Handle resize (cols/rows/font metrics/DPI) and transport resize notification.
- [ ] Handle focus/caret blink state.

### Phase 3 - Input + clipboard + mouse MVP
- [ ] Add WinForms key mapper (control keys, modifiers, function keys, keypad modes where supported).
- [ ] Wire `KeyDown`/`KeyPress`/`WndProc` to avoid duplicate input.
- [ ] Add mouse wheel scrollback and basic mouse click/drag selection (MVP).
- [ ] Add clipboard copy/paste shortcuts and selection auto-copy behavior decision.

### Phase 4 - IME committed text MVP
- [ ] Handle `WM_IME_COMPOSITION` `GCS_RESULTSTR` committed text via `ImmGetCompositionString`.
- [ ] Ensure normal `WM_CHAR` path and IME path do not double-send.
- [ ] Document preedit overlay limitation/follow-up.

### Phase 5 - Sample demo (required by scope)
- [ ] Add `samples/XtermSharp.Net.WinForms.Demo` project to solution.
- [ ] Implement simple echo transport (no SSH/PTY) and Form host.
- [ ] Verify sample runs and demonstrates type/echo/resize/scroll/paste.

### Phase 6 - Tests/docs/verification
- [ ] Add unit tests for WinForms key mapper / IME result extraction helper (platform-gated as needed).
- [ ] Add smoke/integration test where feasible (Windows-only).
- [ ] Update `README.md` / package docs / changelog as required by repo workflow.
- [ ] Run required verification and record outcomes.

## Verification commands

Run from `XtermSharp.Net/`:

```powershell
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test XtermSharp.Net.slnx --no-build -c Debug
dotnet format XtermSharp.Net.slnx --verify-no-changes --severity warn
pwsh -NoProfile -File tools/dev.ps1 lint
pwsh -NoProfile -File tools/dev.ps1 build
pwsh -NoProfile -File tools/dev.ps1 test
```

Manual smoke:

```powershell
dotnet run --project samples/XtermSharp.Net.WinForms.Demo/XtermSharp.Net.WinForms.Demo.csproj -c Debug
```

Expected smoke: window opens, typed text echoes, resize reflows, mouse wheel scrolls, paste works, selection copy works, close disposes cleanly.

## Dependencies / handoff notes

- Depends on existing core/Skia APIs remaining stable (`Terminal`, `ITerminalTransport`, `SkiaTerminalRenderer`, `TerminalRenderSnapshot`).
- `TerminalBridge` reuse/extraction is the main internal design choice; see `implementation-questions-choices.md`.
- Windows-only project: CI/build agents must have Windows targeting pack/.NET SDK capable of building WinForms.
- No `CsSshClient.net`/mRemoteNG integration in this version; future integration can consume the sample/control API.

## Outcome / source references

- Workspace source/project: `docs/projects/20261229-2038-xtermsharp-winforms-direct-bridge/README.md`
- MCP research copy (self-contained): `docs/project-prompts/0.2.44/research-context.md`
- Deep research Q1 + answer (self-contained): `docs/project-prompts/0.2.44/q1-winforms-skia-terminal-ime-input-architecture.md`, `docs/project-prompts/0.2.44/q1-answer.md`
- Key local references: `src/XtermSharp.Net.Avalonia/Controls/TerminalControl.cs`, `src/XtermSharp.Net.Avalonia/Bridge/TerminalBridge.cs`, `src/XtermSharp.Net.Avalonia/Input/KeyMapper.cs`, `src/XtermSharp.Net.Skia/Rendering/SkiaTerminalRenderer.cs`, `samples/XtermSharp.Net.Avalonia.Demo/`.
- External refs (MCP-sourced): Microsoft Learn `SKControl`/`SKGLControl` API, WM_IME_* docs; Context7 `/dotnet/skiasharp`.
