# Architecture

Shared core plus UI hosts, one dependency direction:

```text
XtermSharp.Net            headless engine + shared bridge - no UI, no I/O
      ^                  ^
      |                  | ProjectReference (and NuGet dependency)
      |        XtermSharp.Net.Avalonia / XtermSharp.Net.WinForms
      |        (Avalonia / WinForms controls, input, fonts)
XtermSharp.Net.Skia, XtermSharp.Net.Fonts.Universal
```

The engine never references the control layers, and no package references any
host application, SSH client or PTY implementation. Both frontends consume the
same `XtermSharp.Net.Bridge.TerminalBridge` and `XtermSharp.Net.Skia` renderer.

## Repository layout

```text
src/XtermSharp.Net/             engine assembly (IsTrimmable, IsAotCompatible)
  Terminal.cs                   public state machine façade: Feed, Resize, reports
  Bridge/                       shared TerminalBridge + SearchMatchInfo (UI-agnostic)
  TerminalOptions.cs            construction-time options (grid, scrollback, gates)
  ITerminalDelegate.cs          host callbacks (send, title, size, window reports)
  ITerminalTransport.cs         transport seam (DataReceived/Disconnected/Send/Resize)
  ITerminalOutputSink.cs        minimal write-only sink for engine replies
  EscapeSequenceParser.cs       VT state machine (internal)
  InputHandlers/                CSI/OSC/DCS/ESC dispatch (internal)
  BufferSet.cs / Buffer.cs      primary + alternate screen grids
  BufferLine.cs / Line.cs       line storage and attribute runs
  LineFragment.cs / CharData.cs packed cell + fragment representation
  ReflowNarrower.cs / ReflowWider.cs / ReflowStrategy.cs
  SearchService.cs / SelectionService.cs
  Renderer/Renderer.cs          palette constants and colour matching helpers
  Utils/CircularList.cs         scrollback ring buffer
src/XtermSharp.Net.Avalonia/    Avalonia control assembly (net8.0;net10.0)
  Controls/TerminalControl.cs   Skia-drawn control, input, selection, scroll, zoom
  Input/KeyMapper.cs            keyboard → VT/xterm byte sequences
  Fonts/FontCatalog.cs          bundled font registration and resolution
  Assets/                       four terminal faces + license texts
src/XtermSharp.Net.WinForms/    WinForms control assembly (net10.0-windows10.0.19041.0)
  Controls/TerminalControl.cs   software SKControl host, paint, input, selection, IME
  Input/WinFormsKeyMapper.cs    WinForms keys -> VT/xterm byte sequences
  Input/WinFormsImeHandler.cs   IMM32 committed-text IME handling
  Fonts/FontCatalog.cs          WinForms font resolution helper
tests/XtermSharp.Net.Tests/                engine conformance suite
tests/XtermSharp.Net.Avalonia.Tests/       headless Skia control tests
tests/XtermSharp.Net.WinForms.Tests/       WinForms key mapper / IME helper tests
tools/XtermSharp.Net.Fuzz/                 SharpFuzz/libFuzzer harness (not packed)
samples/XtermSharp.Net.Avalonia.Demo/      minimal Avalonia host (not packed)
samples/XtermSharp.Net.WinForms.Demo/      minimal WinForms host (not packed)
docs/                                      this documentation set
```

## Data flow

Inbound bytes (process output, SSH channel, replay file):

```text
transport → TerminalBridge.Write / Terminal.Feed(ReadOnlySpan|byte[]|string|nint,int)
  → EscapeSequenceParser state machine
    → InputHandler → CSI/ESC/OSC/DCS handlers
      → Terminal commands → BufferSet/Buffer cell grid, cursor, modes, attributes
        → DataEmitted / events / dirty range
          → TerminalControl.Render (Skia) or host buffer read
```

Outbound bytes (keystrokes, mouse reports, device replies):

```text
KeyMapper / Terminal.SendEvent / Terminal.EncodeMouseButton
  → ITerminalOutputSink (TerminalBridge) → ITerminalTransport.Send
```

Engine replies to the remote side (DA, DSR, DECRQSS, `CSI t`, OSC colour
queries) never call the transport directly: they surface through
`ITerminalDelegate.Send`, `Terminal.DataEmitted`, or the bridge's sink, so the
host owns the wire.

## Threading contract

`Terminal` is **not** thread-safe. Every entry point that mutates or reads
terminal state — `Feed`, `Resize`, buffer reads, `SearchService`,
`SelectionService` — must be serialized by the host.

`TerminalBridge` implements that contract:

- one private lock object (`object`, because the package also targets `net8.0`)
  guards all engine access and is exposed as `AcquireLock()` for host-side
  editors that need a consistent read;
- inbound payloads are fed in 512-byte slices with roughly a 4 ms parse budget
  per slice and a 1 ms yield, so a flood cannot starve the UI thread;
- a dirty flag (`MarkDirty` / `ConsumeDirty`) coalesces redraws; the Avalonia
  control repaints on a 16 ms `DispatcherTimer` and the WinForms control on a
  16 ms WinForms `Timer`, only when the flag is set or the cursor blink phase
  changed;
- `ITerminalTransport.DataReceived` may arrive on any thread; the bridge copies
  the `ReadOnlyMemory<byte>` (via `ArrayPool`) before feeding, because the
  documented payload lifetime is the callback only.

## API boundary

Public surface is tracked by `Microsoft.CodeAnalysis.PublicApiAnalyzers`
(`PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt`) in all shipped libraries.

Public in the engine: `Terminal`, `TerminalOptions`, `CursorStyle`, `Color`,
`MouseMode`, `MouseProtocolEncoding`, `WindowManipulationCommand`,
`ITerminalDelegate`/`TerminalDelegate`, the read-only buffer projection
(`ITerminalBuffer`, `IBufferLine`, `BufferCell`), `SearchService` (construction,
`Invalidate`, `Invalidated`), `SelectionService`, the shared bridge
(`TerminalBridge` / `SearchMatchInfo` under `XtermSharp.Net.Bridge`), and the
transport contracts `ITerminalTransport` / `ITerminalOutputSink`.

Internal: `EscapeSequenceParser`, `InputHandler` and its extension classes,
`BufferSet`, `Buffer`, `Line`, `LineFragment`, `CharData`, `CharacterAttribute`,
`Renderer`, `Reflow*`, `Utils.CircularList`, plus the mutation half of
`SearchService`.

`InternalsVisibleTo` grants the test assemblies (`XtermSharp.Net.Tests`,
`XtermSharp.Net.Avalonia.Tests`, `XtermSharp.Net.WinForms.Tests`) and the
Avalonia/WinForms packages access to a small, documented set of engine
internals (concrete `Buffer`, `FLAGS`, `Renderer` palette constants,
`RuneHelper`, search snapshots). `InternalAPI.*.txt` files are
wired as additional files but are not enforced yet: PublicApiAnalyzers 4.14.0
does not validate internal API files (investigation recorded in the extraction
plan). Keeping engine internals inside the Avalonia package is a deliberate
trade: it preserves the fuzz-verified renderer instead of rewriting it against a
public-only API.

## Host integration seams

- **Headless hosts** implement `ITerminalDelegate` (or derive from
  `TerminalDelegate`), call `Terminal.Feed`, and read `Terminal.Buffer`.
- **Avalonia and WinForms hosts** create a `TerminalBridge` (optionally with
  `TerminalOptions`) from `XtermSharp.Net.Bridge`, attach an
  `ITerminalTransport`, and place the respective `TerminalControl` in the
  visual tree/form. Both controls' parameterless constructors create their own
  bridge, reachable through `TerminalControl.Bridge`, for XAML/designer use.
- **Transport adapters** are the only place that knows about SSH, PTYs or
  sockets; the packages ship none (the demo uses an in-process echo pipe), which
  keeps the library free of OS/PTY hosting and full GUI host responsibilities.

## Failure and robustness model

- Every count, coordinate and payload arriving from the wire is clamped before
  use (scroll regions, insert/delete counts, tab counts, rectangle reports, OSC
  payload caps); hostile streams degrade instead of throwing or allocating
  without bound.
- `TerminalOptions.EnableLogging` is off by default: unhandled CSI/ESC/OSC/DCS
  sequences would otherwise write to `Console` thousands of times under the
  parser lock.
- A transport disconnect is surfaced as a payload-less `Disconnected` event; the
  bridge prints a neutral `[connection closed]` notice and stops feeding.
- Known defect: narrowing reflow (`ReflowNarrower`) can throw
  `IndexOutOfRangeException` on some resizes. It is outside the extraction scope
  and tracked in the extraction gap register (`todo-reflow-resize-crash.md` in
  the parent `CsSshClient.net` repository) with a minimized reproducer.

## Versioning and packaging

- `MinVer` derives versions from Git tags (`v1.2.3` → `1.2.3`); untagged builds
  are `0.1.0-alpha.0.N`.
- Central package management: versions live in `Directory.Packages.props`,
  projects carry versionless `PackageReference` items.
- `dotnet pack` emits `.nupkg` + `.snupkg` per package with `lib/net8.0`,
  `lib/net10.0`, XML docs, the repository README, the icon, and the font license
  files under `licenses/`.
