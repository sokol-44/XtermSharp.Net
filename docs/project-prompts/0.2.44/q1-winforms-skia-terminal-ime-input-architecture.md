# Deep Research Question: WinForms SKControl terminal control — IME, key routing, DPI/focus architecture

Execute deep web research before giving answer.

## Context (self-contained)

```yaml
project: XtermSharp.Net (C#/.NET terminal emulator library)
goal: add native WinForms frontend/control (planned name XtermSharp.Net.WinForms) as alternative to embedding Avalonia terminal control inside WinForms host
motivation: remove Avalonia-in-WinForms HWND/focus modal-dialog desync class and Avalonia/native deployment weight for WinForms hosts (e.g. mRemoteNG plugin host)
existing_components:
  core: XtermSharp.Net Terminal engine (VT parser/buffer/state), transport-agnostic byte pipe ITerminalTransport { DataReceived; Disconnected; Send(ReadOnlySpan<byte>); Resize(cols,rows,widthPx,heightPx) }
  renderer: XtermSharp.Net.Skia SkiaTerminalRenderer.Render(SKCanvas, Terminal, TerminalRenderSnapshot) - draws terminal cell grid; caller holds terminal lock
  reference_frontend: XtermSharp.Net.Avalonia TerminalControl + TerminalBridge (lock/dirty/feed/resize/search/selection/clipboard events) + KeyMapper (key->VT bytes)
  sample_pattern: Avalonia demo uses in-process echo transport (no SSH/PTY)
planned_mvp:
  host: SkiaSharp.Views.WindowsForms SKControl (software, System.Windows.Forms.Control) PaintSurface/OnPaintSurface draws via existing Skia renderer
  alt_considered: SKGLControl (OpenTK GLControl base; SkiaSharp v3 notes constructor/base changes) - likely not MVP
  features: paint/invalidate, resize->terminal resize, cursor blink timer, keyboard/mouse/scroll/selection, clipboard, focus, DPI/per-monitor, IME committed text
  sample: simple WinForms demo in samples folder using echo transport (no SSH/PTY)
known_api_facts:
  SKControl: namespace SkiaSharp.Views.Desktop, assembly SkiaSharp.Views.WindowsForms.dll; OnPaintSurface(SKPaintSurfaceEventArgs e) must call base; e.Surface.Canvas; e.Info.Width/Height; CanvasSize
  terminal_threading: engine not thread-safe; transport DataReceived may arrive on background thread; UI paint/input on WinForms UI thread; lock required around engine read/render
  ime_facts: WM_IME_STARTCOMPOSITION/WM_IME_COMPOSITION/WM_IME_ENDCOMPOSITION; WM_IME_COMPOSITION lParam has GCS_* flags; committed text via ImmGetCompositionString(GCS_RESULTSTR); unhandled messages fall to DefWindowProc/default IME window
upstream_refs:
  - https://github.com/mono/SkiaSharp
  - https://deepwiki.com/mono/SkiaSharp
  - https://github.com/xtermjs/xterm.js (terminal behavior reference only)
  - https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skcontrol?view=skiasharp-views
  - https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skglcontrol?view=skiasharp-views
  - https://learn.microsoft.com/windows/win32/intl/input-method-manager-messages
  - https://learn.microsoft.com/windows/win32/intl/wm-ime-composition
  - https://learn.microsoft.com/windows/win32/intl/processing-the-wm-ime-composition-message
```

## Constraints

```yaml
- no_local_project_file_access_for_answerer; question must be answerable from context + web research
- scope: WinForms custom control for terminal emulator (not TextBox/RichTextBox); rendering is custom Skia paint
- must not depend on Avalonia
- MVP priority: correct text/VT input, no double-send, no lost committed IME text, stable resize/focus/paint
- CJK IME preedit overlay desirable but can be phased if risky; committed text correctness is mandatory
- keep design minimal and compatible with existing terminal engine lock/transport model
- Windows-only acceptable for this frontend
```

## Questions for research

```yaml
q1_input_routing:
  ask: "For a custom WinForms Control (SKControl subclass) used as a terminal, what is the recommended WndProc/message routing for WM_KEYDOWN/WM_SYSKEYDOWN/WM_CHAR/WM_DEADCHAR/WM_IME_* so control keys produce VT sequences once, printable text uses UTF-16 chars correctly, and IME committed text is not double-sent?"
  details:
    - "How to distinguish WM_CHAR text produced by normal keyboard vs IME commit paths?"
    - "When should IsInputChar/IsInputKey/PreProcessMessage/ProcessCmdKey be overridden?"
    - "How to suppress Tab/arrow/Enter/default handling while still allowing IME?"

q2_ime_composition:
  ask: "What is the minimal correct pattern for handling WM_IME_STARTCOMPOSITION/WM_IME_COMPOSITION/WM_IME_ENDCOMPOSITION in a custom-painted terminal control?"
  details:
    - "Use ImmGetCompositionStringW with GCS_RESULTSTR/GCS_COMPSTR/GCS_CURSORPOS; memory/buffer sizing (UTF-16 byte length)."
    - "When to pass to DefWindowProc vs consume; IME context (HIMC) lifecycle."
    - "How to support committed CJK text now and leave room for preedit overlay later (composition window position via ImmSetCompositionWindow/COMPOSITIONFORM?)."

q3_render_invalidate:
  ask: "For SKControl-based high-frequency terminal repaint (~60fps dirty-flag timer, or event-driven invalidation), what are best practices for invalidation, paint, and avoiding flicker/tearing in WinForms?"
  details:
    - "Invalidate() vs Refresh(); UserPaint/AllPaintingInWmPaint/OptimizedDoubleBuffer interaction with SKControl."
    - "Any issues with SKControl on high-DPI / per-monitor DPI v2?"

q4_focus_dpi:
  ask: "What focus and DPI/per-monitor behavior is required for a custom WinForms terminal control?"
  details:
    - "SetStyle/selectable/focus cues; WM_GETDLGCODE if needed for arrows/tab/char input."
    - "DpiChanged/OnDpiChangedAfterParent/DeviceDpi handling to recompute cell metrics and terminal cols/rows."

q5_arch_shape:
  ask: "Propose a minimal class structure for XtermSharp.Net.WinForms that mirrors Avalonia control responsibilities but uses WinForms idioms."
  details:
    - "TerminalControl(SKControl) + TerminalBridge reuse + WinFormsKeyMapper + ImeHandler/helper."
    - "Where to marshal transport background callbacks to UI thread (SynchronizationContext/BeginInvoke)."
```

## Desired answer format

- Recommended design (concrete, minimal code shape) with rationale.
- Race-by-race handling matrix (input message ordering, IME commit vs WM_CHAR, paint vs terminal lock, resize vs DPI change, transport callback vs dispose).
- Test cases to add (unit + manual smoke + Windows IME scenarios).
- Risks/regressions to watch.
- Propose additional tools (libraries/programs/etc) that will help.
- Additional research general question case and if possible suggest different point of view and present it.
- Provide links for all answers.
- Include concrete WinForms API names/signatures and SkiaSharp API names where relevant.