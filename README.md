# XtermSharp.Net

[![Ask DeepWiki](https://img.shields.io/badge/Ask-DeepWiki-2088FF?logo=readthedocs&logoColor=white)](https://deepwiki.com/sokol-44/XtermSharp.Net)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)
[![NuGet XtermSharp.Net](https://img.shields.io/nuget/v/XtermSharp.Net.svg?label=XtermSharp.Net)](https://www.nuget.org/packages/XtermSharp.Net)
[![NuGet XtermSharp.Net.Skia](https://img.shields.io/nuget/v/XtermSharp.Net.Skia.svg?label=XtermSharp.Net.Skia)](https://www.nuget.org/packages/XtermSharp.Net.Skia)
[![NuGet XtermSharp.Net.Avalonia](https://img.shields.io/nuget/v/XtermSharp.Net.Avalonia.svg?label=XtermSharp.Net.Avalonia)](https://www.nuget.org/packages/XtermSharp.Net.Avalonia)
[![NuGet XtermSharp.Net.WinForms](https://img.shields.io/nuget/v/XtermSharp.Net.WinForms.svg?label=XtermSharp.Net.WinForms)](https://www.nuget.org/packages/XtermSharp.Net.WinForms)
[![NuGet XtermSharp.Net.Fonts.Universal](https://img.shields.io/nuget/v/XtermSharp.Net.Fonts.Universal.svg?label=XtermSharp.Net.Fonts.Universal)](https://www.nuget.org/packages/XtermSharp.Net.Fonts.Universal)

## Overview

XtermSharp.Net is a modern **.NET 8 / .NET 10** terminal emulation library,
derived from [`migueldeicaza/XtermSharp`](https://github.com/migueldeicaza/XtermSharp)
(MIT), which itself is a C# port of [`xtermjs/xterm.js`](https://github.com/xtermjs/xterm.js).
It turns a stream of VT100/VT220/xterm bytes into a screen grid, cursor state,
colour state and host-facing events — with no UI dependency in the engine.

The repository ships five packages:

- **XtermSharp.Net** — the headless terminal engine: escape-sequence parser,
  screen/scrollback buffers, reflow, search, selection, colour and mode state,
  plus the shared `TerminalBridge` under `XtermSharp.Net.Bridge`.
  Suitable for SSH clients, PTY hosts, multiplexers, log replayers and tests.
- **XtermSharp.Net.Skia** — framework-neutral SkiaSharp renderer: font loading
  (bytes/streams, no disk IO), deterministic fallback resolution, cell metrics,
  and glyph/background rendering.
- **XtermSharp.Net.Avalonia** — the Avalonia 12.1.6 control layer:
  TerminalControl (Skia-rendered), KeyMapper (keyboard/mouse → VT bytes), and
  font catalog, over the shared core `TerminalBridge`.
- **XtermSharp.Net.WinForms** — the WinForms control layer (`net10.0-windows10.0.19041.0`):
  Software `SKControl`-hosted TerminalControl, mouse/keyboard input, clipboard,
  and IMM32 committed-text IME handling.
- **XtermSharp.Net.Fonts.Universal** — default embedded universal terminal
  font packs (bytes/manifests, no IO) for use with the Skia renderer.

All target `net8.0`/`net10.0` except the Windows-only `XtermSharp.Net.WinForms`
package (`net10.0-windows10.0.19041.0`); they build with warnings-as-errors and
pass package validation. The core and font/renderer libraries are marked trimmable and AOT-compatible.

## Features

**Parsing and emulation**

- CSI, ESC, OSC and DCS sequences with 7-bit and 8-bit (C1) controls, strict
  UTF-8 decoding, and wide / zero-width character handling.
- Cursor movement and addressing: CUP/HVP, CUU/CUD/CUF/CUB, CHA/VPA, CNL/CPL,
  CHT/CBT, DECSC/DECRC, origin mode (DECOM), margin mode (DECLRMM/DECSLRM).
- Editing and scrolling: IL/DL, ICH/DCH/ECH, SU/SD, IND/RI/NEL, REP, DECSTBM
  scroll regions, insert mode (IRM), wraparound (DECAWM) with reverse wraparound.
- Screens: primary and alternate buffers, DECCOLM 80/132, DECALN, full reset
  (RIS) and soft reset (DECSTR), scrollback retained across screen switches.
- Attributes and colour: SGR (bold/faint/italic/underline/blink/inverse/hidden/
  strikethrough), 16- and 256-colour palettes,
  `SGR 38/48` truecolor input mapped onto the nearest palette entry,
  OSC 4/104 palette redefinition, OSC 10/11/12 dynamic colours with
  OSC 110/111/112 resets.
- Terminal features: OSC 0/1/2 titles, OSC 8 hyperlinks, OSC 52 clipboard with
  host-controlled gates, bracketed paste flag, focus reporting (DECSET 1004),
  DECSCUSR cursor styles, answerback (ENQ), VT52 submode, DEC special graphics
  and G0/G1 charset designation.
- Rectangular and protected-cell operations: DECSCA, DECFRA, DECERA, DECSERA,
  DECCRA, DECRQCRA screen checksum.
- Mouse reporting: X10, VT200, button-event and any-event tracking with normal
  and SGR encoding (`EncodeMouseButton`, `SendEvent`, `SendMouseMotion`).
- Device and window reports routed through `ITerminalDelegate` (DA, DSR, DECRQSS,
  `CSI t` window manipulation, size-changed notifications).

**Host-facing API**

- `Terminal.Feed(byte[])`, `Feed(IntPtr, int)` and `Feed(string)` entry points;
  responses surface through `ITerminalDelegate.Send` or `DataEmitted`.
- Events for bubbles, line feeds, scrolling, title changes, clipboard
  requests/queries and cursor-style changes.
- `SearchService` (snapshot-based `FindText`/`FindNext`/`FindPrevious`),
  `SelectionService`, and `ExportText` (screen, scrollback or selection) for
  accessibility and diagnostics.
- `TerminalOptions` covers grid size, scrollback, tab stops, answerback,
  link handling, clipboard gates and parser logging — all opt-in.

**Robustness**

- Every count, coordinate and payload that arrives from the wire is bounded;
  hostile streams clamp instead of throwing or allocating without limit.
- Regression corpus of xterm.js escape-sequence fixtures, vttest-style
  scenarios, DoS/bounds tests and minimized fuzz-crash replays.

> **Thread safety:** `Terminal` is not thread-safe. Serialize `Feed`, `Resize`
> and any buffer read with a lock owned by the host (as `TerminalBridge` does).

## Architecture & Repository Layout

`	ext
src/XtermSharp.Net/                 headless engine (no Avalonia, no SkiaSharp)
  Terminal.cs                       public terminal state, Feed, resize, reports
  TerminalOptions.cs                configuration (grid, scrollback, gates)
  ITerminalDelegate.cs              host callbacks (send, title, size, window)
  Bridge/TerminalBridge.cs          shared locked feed, dirty flag, DSR/DA routing, search
  EscapeSequenceParser.cs           VT state machine (internal)
  InputHandlers/                    CSI/OSC/DCS/ESC command dispatch (internal)
  BufferSet.cs / Buffer.cs          primary + alternate screen grids
  BufferLine.cs / Line.cs           line storage and cell runs
  CharData.cs                       packed cell (rune + attribute + hyperlink)
  Utils/CircularList.cs             scrollback ring buffer
  Reflow*.cs                        resize reflow strategies
  SearchService.cs                  snapshot search over screen + scrollback
  SelectionService.cs               selection model and normalisation
src/XtermSharp.Net.Skia/            framework-neutral Skia renderer
  Fonts/                            font config/source/pack/fallback resolver
  Rendering/                        SkiaTerminalRenderer, render snapshot/context
src/XtermSharp.Net.Avalonia/        Avalonia control layer
  Controls/TerminalControl.cs       Skia-drawn control, input, selection, scrolling
  Input/KeyMapper.cs                keyboard -> VT/xterm byte sequences
  Fonts/FontCatalog.cs              font configuration/catalog helpers
src/XtermSharp.Net.WinForms/        WinForms control layer (net10.0-windows10.0.19041+)
  Controls/TerminalControl.cs       software SKControl paint, input, selection, IME
  Input/WinFormsKeyMapper.cs        WinForms keys -> VT/xterm byte sequences
  Input/WinFormsImeHandler.cs       IMM32 committed-text IME handling
  Fonts/FontCatalog.cs              WinForms font resolution helper
src/XtermSharp.Net.Fonts.Universal/ default embedded font packs (no IO)
  Fonts/UniversalTerminalFonts.cs   primary/fallback packs + default config
  Assets/                           embedded font files
  Licenses/                         font license texts
  font-manifest.json                provenance/metadata manifest
tests/                              engine + Skia + Avalonia (headless) + WinForms test suites
samples/                            minimal consumer demos (Avalonia + WinForms)
tools/                              fuzz harness and developer tooling
docs/                               architecture, compatibility matrix, import history
`

Data flow:

```text
PTY / SSH bytes
  → Terminal.Feed(...)                     (host holds the lock)
    → EscapeSequenceParser state machine
      → InputHandlers → Terminal commands
        → BufferSet/Buffer cell grid, cursor, modes, colour
          → DataEmitted / events / dirty range
            → TerminalControl redraw (Skia) or host buffer read
```

Keyboard and mouse travel the other way: `KeyMapper` and
`Terminal.EncodeMouseButton`/`SendEvent` produce VT bytes that the host writes
back to the PTY. The engine never performs I/O itself.

Deeper documentation: [docs/architecture.md](docs/architecture.md) (module map,
threading contract, API boundary), [docs/terminal-compatibility.md](docs/terminal-compatibility.md)
(sequence and report matrix), [docs/history-import.md](docs/history-import.md)
(provenance and splice) and [docs/vttest.md](docs/vttest.md) (score sheet).

## Usage

### Headless engine

```bash
dotnet add package XtermSharp.Net
```

```csharp
using System.Text;
using XtermSharp.Net;

var terminal = new Terminal(
    new TerminalDelegate(),
    new TerminalOptions { Cols = 120, Rows = 32, Scrollback = 5000 });

// Responses the terminal owes the remote side (DSR, DA, DECRQSS, mouse reports)
// are delivered to ITerminalDelegate.Send - override it to write to your PTY.
// DataEmitted additionally carries engine-emitted metadata payloads.
terminal.BellEvent += source => Console.Beep();

// Remote output, as it arrives. Serialize calls with the rest of your state.
terminal.Feed(Encoding.UTF8.GetBytes("\x1b[1;32mhello\x1b[0m\r\n"));

// Read back what is on screen (include the scrollback).
Console.WriteLine(terminal.ExportText(includeScrollback: true));

// Keyboard/mouse input is the host's job; resize must be forwarded.
terminal.Resize(100, 40);
```

Provide `ITerminalDelegate` when you need window-size reports, title changes or
a trust decision for buffer-reading sequences (`DECRQCRA`). `TerminalOptions`
control scrollback depth, tab width, answerback, OSC 52 clipboard permissions and
parser logging.

`ITerminalTransport` (inbound bytes, send, resize) and `ITerminalOutputSink`
(outbound reply bytes) describe the host-side pipe; the Avalonia control package
implements them so the UI layer never depends on a concrete SSH/PTY client.

### Avalonia control

```bash
dotnet add package XtermSharp.Net.Avalonia
```

```csharp
using Avalonia.Controls;
using XtermSharp.Net;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.Avalonia.Controls;

var bridge = new TerminalBridge(new TerminalOptions { Cols = 120, Rows = 32 });
var control = new TerminalControl(bridge)
{
    FontFamily = "JetBrains Mono",
    FontSize = 14,
};

// Feed a transport that implements ITerminalTransport (SSH channel, PTY, ...).
bridge.Attach(transport);

// Host window content
var window = new Window { Content = control };
```

The control also has a parameterless constructor for XAML/templates. It is mapped
into Avalonia's default XML namespace (so `<TerminalControl/>` needs no prefix) and
into `https://github.com/sokol-44/XtermSharp.Net` with the `xterm` prefix; the
self-created bridge is reachable through `Terminal.Bridge` for `Attach`:

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:xterm="https://github.com/sokol-44/XtermSharp.Net">
    <xterm:TerminalControl x:Name="Terminal" FontFamily="JetBrains Mono" />
</Window>
```

```csharp
Terminal.Bridge.Attach(transport); // then start feeding
```

`TerminalBridge` runs the parser under a lock, coalesces redraws behind a dirty
flag, routes device reports back through the transport, and exposes search,
scrollback clearing and clipboard-query responses. `TerminalControl` owns
Skia drawing, selection, scrolling, zoom and search notifications.

A runnable end-to-end host (window + control + an in-process echo transport, no
SSH/PTY) lives in `samples/XtermSharp.Net.Avalonia.Demo`:
`dotnet run --project samples/XtermSharp.Net.Avalonia.Demo`.

### WinForms control

```bash
dotnet add package XtermSharp.Net.WinForms
```

```csharp
using System.Windows.Forms;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

var bridge = new TerminalBridge(new TerminalOptions { Cols = 120, Rows = 32 });
var control = new TerminalControl(bridge)
{
    Dock = DockStyle.Fill,
    FontFamily = "JetBrains Mono",
    FontSize = 14,
};

// Feed a transport that implements ITerminalTransport (SSH channel, PTY, ...).
bridge.Attach(transport);

var form = new Form { Controls = { control } };
```

The parameterless constructor creates its own bridge, reachable through
`control.Bridge` for `Attach`. The control renders through the shared Skia
renderer on a software `SKControl`, handles resize/DPI cell metrics, keyboard
mapping, mouse selection/scrolling and clipboard (`Ctrl+Shift+C/V`,
`Shift+Insert`, selection auto-copy), and IMM32 committed-text IME input.
Inline IME preedit overlay remains a documented follow-up; the OS composition
window is positioned at the terminal caret.

A runnable end-to-end host lives in `samples/XtermSharp.Net.WinForms.Demo`:
`dotnet run --project samples/XtermSharp.Net.WinForms.Demo`. It uses an
in-process echo transport (no SSH/PTY).

Differences from the Avalonia control (WinForms MVP):

- Windows-only TFM (`net10.0-windows10.0.19041.0`) and software `SKControl` host
  (`SKGLControl` is not included).
- Public surface covers `Bridge`, `FontFamily`, `FontSize`,
  `ResolvedFontDescription`, `RefreshDpiMetrics()`, `CopySelection()`,
  `Paste()` and `SelectAll()`; Avalonia's `SearchRequested`/`ZoomRequested`
  events and custom keybinding surface are not included.
- Clipboard shortcuts: `Ctrl+Shift+C`/`Ctrl+Insert` copy, `Ctrl+Shift+V`/
  `Shift+Insert` paste, `Ctrl+Shift+A` select all; selection auto-copies on
  mouse up; right-click pastes when a selection exists (otherwise the host
  context menu can open).
- IME sends committed `GCS_RESULTSTR` text and positions the OS composition
  window at the caret; inline preedit rendering is a follow-up.

### Skia renderer / fonts

``ash
dotnet add package XtermSharp.Net.Skia
dotnet add package XtermSharp.Net.Fonts.Universal
`

`csharp
using XtermSharp.Net;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Rendering;

var terminal = new Terminal(new TerminalOptions { Cols = 80, Rows = 24 });
var config = UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false);
using var renderer = new SkiaTerminalRenderer(config, fontSize: 14f);
// renderer.Render(skiaCanvas, terminal, snapshot);
`

See [docs/library-usage.md](docs/library-usage.md) for the full external API reference (all packages, including LibraryInfo).

## Compatibility

| Package | Target frameworks | Dependencies | Platforms |
| --- | --- | --- | --- |
| XtermSharp.Net | 
et8.0, 
et10.0 | NStack.Core 0.12.0 | Any (headless, trimmable, AOT-compatible) |
| XtermSharp.Net.Skia | 
et8.0, 
et10.0 | XtermSharp.Net, SkiaSharp 3.119.2 | Any platform supported by SkiaSharp (trimmable, AOT-compatible) |
| XtermSharp.Net.Avalonia | 
et8.0, 
et10.0 | XtermSharp.Net, XtermSharp.Net.Skia, XtermSharp.Net.Fonts.Universal, Avalonia 12.1.6, Avalonia.Skia 12.1.6 | Windows, Linux, macOS (whatever Avalonia supports) |
| XtermSharp.Net.Fonts.Universal | 
et8.0, 
et10.0 | XtermSharp.Net.Skia | Any (embedded font assets, no IO, trimmable, AOT-compatible) |
| XtermSharp.Net.WinForms | net10.0-windows10.0.19041.0 | XtermSharp.Net, XtermSharp.Net.Skia, XtermSharp.Net.Fonts.Universal, SkiaSharp.Views.WindowsForms 3.119.4 | Windows 10 2004+ (WinForms) |

Emulation targets VT100/VT220 and `xterm`/`xterm-256color`, including the
sequences listed under [Features](#features). The supported/unsupported matrix
is maintained in `docs/terminal-compatibility.md`; assertions verified against
`vttest` are recorded in `docs/vttest.md`.

## Development

Prerequisites: **.NET 10 SDK** (10.0.404 or newer). It builds and tests the
`net8.0` target as well; no separate .NET 8 SDK is needed.

```bash
dotnet restore XtermSharp.Net.slnx
dotnet build XtermSharp.Net.slnx -c Debug
dotnet test XtermSharp.Net.slnx
dotnet format XtermSharp.Net.slnx --verify-no-changes
dotnet pack XtermSharp.Net.slnx -c Release -o artifacts/packages
```

- Warnings are errors; the solution must stay clean on every target framework.
- Package versions come from Git tags via **MinVer** (`v1.2.3` → `1.2.3`);
  untagged builds are `0.1.0-alpha.0.N`.
- Dependencies are pinned centrally in `Directory.Packages.props`; add a
  `PackageVersion` there and a versionless `PackageReference` in the project.
- Test projects use xUnit v3 3.2.2 with `Avalonia.Headless.XUnit` 12.1.6;
  pixel assertions run headless Skia.
- WinForms tests target `net10.0-windows10.0.19041.0` and run on Windows only.
  Because the shared cross-platform CI filter (`-f net10.0`) skips that TFM,
  run them explicitly on Windows:
  `dotnet test tests/XtermSharp.Net.WinForms.Tests/XtermSharp.Net.WinForms.Tests.csproj -c Release`.
  CI runs this step on Windows and the release workflow gates `pack` on it.
- The engine tree keeps upstream formatting and is fuzzed; see
  [CONTRIBUTING.md](CONTRIBUTING.md) before changing parser or buffer code.

## Documentation

- [docs/library-usage.md](docs/library-usage.md) - basic usage and external API reference/examples (including `LibraryInfo`).
- [docs/architecture.md](docs/architecture.md) - package layout, data flow, threading contract, API boundary.
- [docs/terminal-compatibility.md](docs/terminal-compatibility.md) - supported sequences, options, security gates, gaps.
- [docs/history-import.md](docs/history-import.md) - upstream pin, splice recipe, lineage verification.
- [docs/vttest.md](docs/vttest.md) - vttest procedure and score sheet.
- DeepWiki (AI-indexed wiki): https://deepwiki.com/sokol-44/XtermSharp.Net — structure is steered by [`.devin/wiki.json`](.devin/wiki.json).

## History & Attribution

- Derived from [`migueldeicaza/XtermSharp`](https://github.com/migueldeicaza/XtermSharp)
  (MIT, Copyright © 2019 Miguel de Icaza), pinned at
  `1bed529cd20748ef9da43753e8dd553f65fc5582` — the exact revision that
  `CsSshClient.net` vendored.
- `migueldeicaza/XtermSharp` is a C# port of
  [`xtermjs/xterm.js`](https://github.com/xtermjs/xterm.js) (MIT), so terminal
  semantics and buffer structures also derive from that project.
- Upstream **Git history is preserved**, not squashed: upstream commits and the
  later `CsSshClient.net` commits that touched the engine are spliced into one
  linear history with `git-filter-repo`, so `git log --follow` and `git blame`
  work across the import boundary. Every unmodified upstream blob keeps its
  original object hash.
- Changes made at import time (line-ending normalization, `Rune` alias,
  `BellEvent`, DECSCUSR cursor style) and the exact import shape are listed in
  [NOTICE](NOTICE). Post-import changes are in [CHANGELOG.md](CHANGELOG.md).

## License

MIT — see [LICENSE](LICENSE) and [NOTICE](NOTICE) for the upstream copyright
notices that must be retained.

## Contributing, support and security

[CONTRIBUTING.md](CONTRIBUTING.md) · [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md) ·
[SUPPORT.md](SUPPORT.md) · [SECURITY.md](SECURITY.md)
