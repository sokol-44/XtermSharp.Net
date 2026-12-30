# 0.2.44 research context (self-contained)

## Source

- Source work item: `docs/projects/20261229-2038-xtermsharp-winforms-direct-bridge/`
- Date: 2026-12-29
- MCP tools used: `microsoft-learn.microsoft_docs_search`, `microsoft-learn.microsoft_docs_fetch`, `context7.resolve-library-id`, `context7.query-docs` (library `/dotnet/skiasharp`).

This file copies the planning-relevant MCP/local findings so the version folder is reviewable without workspace `docs/projects/*` navigation.

## Local codebase facts (verified)

- Core transport seam: `src/XtermSharp.Net/ITerminalTransport.cs` defines `DataReceived`, `Disconnected`, `Send(ReadOnlySpan<byte>)`, `Resize(cols, rows, widthPx, heightPx)`.
- Avalonia reference control: `src/XtermSharp.Net.Avalonia/Controls/TerminalControl.cs` uses `SkiaTerminalRenderer`, builds `TerminalRenderSnapshot`, holds bridge lock during render, uses dispatcher timer (~16 ms) and dirty flag.
- Avalonia bridge: `src/XtermSharp.Net.Avalonia/Bridge/TerminalBridge.cs` owns terminal lock/dirty/feed/slice parsing/resize/search/clipboard events; no Avalonia UI types.
- Avalonia key mapper: `src/XtermSharp.Net.Avalonia/Input/KeyMapper.cs` maps keys/text to VT/UTF-8 bytes (DECCKM/application keypad/modifiers/Alt prefix).
- Skia renderer: `src/XtermSharp.Net.Skia/Rendering/SkiaTerminalRenderer.cs` renders terminal buffer to `SKCanvas`; snapshot models in `Rendering/TerminalRenderModels.cs`.
- Existing sample: `samples/XtermSharp.Net.Avalonia.Demo/` (App + MainWindow + `DemoEchoTransport`, attaches bridge to control).

## MCP research: SkiaSharp WinForms

### Microsoft Learn: `SKControl` (SkiaSharp.Views.Desktop, SkiaSharp.Views.WindowsForms.dll)

URL: <https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skcontrol?view=skiasharp-views>

- `public class SKControl : System.Windows.Forms.Control`
- Property: `CanvasSize` (`SKSize`)
- Method: `protected virtual void OnPaintSurface(SKPaintSurfaceEventArgs e)` (base must be called)
- Event: `public event EventHandler<SKPaintSurfaceEventArgs> PaintSurface`
- Paint args (`SKPaintSurfaceEventArgs`): `Surface` (`SKSurface`), `Info` (`SKImageInfo`).

Pattern:

```csharp
protected override void OnPaintSurface(SKPaintSurfaceEventArgs e)
{
    base.OnPaintSurface(e);
    var canvas = e.Surface.Canvas;
    // draw...
    canvas.Flush();
}
```

### Microsoft Learn: `SKGLControl`

URL: <https://learn.microsoft.com/en-us/dotnet/api/skiasharp.views.desktop.skglcontrol?view=skiasharp-views>

- `public class SKGLControl : OpenTK.GLControl`
- `OnPaintSurface(SKPaintGLSurfaceEventArgs e)` / `PaintSurface` event.
- Args expose `Surface`, `BackendRenderTarget`, `Origin`.
- `GRContext` property.

### Context7 `/dotnet/skiasharp` (highlights)

- WinForms samples use `SKControl`/`SKGLControl` with `PaintSurface`/`OnPaintSurface`.
- SkiaSharp v3 breaking note: `SKGLControl` moved to newer OpenTK `GLControl` base and dropped `GraphicsMode` constructors; custom init must be updated.
- Implication: prefer `SKControl` for MVP terminal control; `SKGLControl` is optional follow-up.

## MCP research: WinForms IME

### Microsoft Learn IME messages

- IME window/messages overview: <https://learn.microsoft.com/windows/win32/intl/ime-messages>
- Input Method Manager messages: <https://learn.microsoft.com/windows/win32/intl/input-method-manager-messages>
- `WM_IME_COMPOSITION`: <https://learn.microsoft.com/windows/win32/intl/wm-ime-composition>
- `WM_IME_STARTCOMPOSITION`: <https://learn.microsoft.com/windows/win32/intl/wm-ime-startcomposition>
- `WM_IME_ENDCOMPOSITION`: <https://learn.microsoft.com/windows/win32/intl/wm-ime-endcomposition>
- Processing `WM_IME_COMPOSITION`: <https://learn.microsoft.com/windows/win32/intl/processing-the-wm-ime-composition-message>

Key facts:
- Composition flow: `WM_IME_STARTCOMPOSITION` -> one or more `WM_IME_COMPOSITION` -> `WM_IME_ENDCOMPOSITION`.
- `WM_IME_COMPOSITION` uses `lParam` `GCS_*` flags (e.g. `GCS_RESULTSTR`, `GCS_COMPSTR`, `GCS_CURSORPOS`, `GCS_DELTASTART`).
- For committed text, read `GCS_RESULTSTR` via `ImmGetCompositionString`; result can contain more than one character.
- If app does not handle IME messages, `DefWindowProc`/default IME window handles them; custom composition rendering requires explicit handling.
- Terminal-control implication: treat `GCS_RESULTSTR` as committed UTF-16 text -> UTF-8 bytes to transport; avoid duplicate send with `WM_CHAR` path.

## Planning implications

- MVP host: software `SKControl` + `SkiaTerminalRenderer`.
- MVP IME: **IMM32** committed result string path (`GCS_RESULTSTR` via `ImmGetCompositionStringW`) only; preedit overlay deferred and documented.
- Required sample (scope addition): `samples/XtermSharp.Net.WinForms.Demo` with in-process echo transport, no SSH/PTY.
- Main risks: IME double-input/loss, key mapping parity, DPI/focus behavior.

## Decision (2026-12-30)

- User reviewed Q1 answer (`q1-answer.md`) and selected: **IMM32 and software `SKControl`** (simpler/more compatible alternative patch).
