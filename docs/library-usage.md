# Library usage

This document shows the basic public API usage for the `XtermSharp.Net` packages.

## Packages

- `XtermSharp.Net` - headless VT/xterm terminal engine (parser, buffers, state).
- `XtermSharp.Net.Skia` - framework-neutral SkiaSharp renderer/font fallback/cell-metric engine.
- `XtermSharp.Net.Avalonia` - Avalonia `TerminalControl` + input helpers.
- `XtermSharp.Net.WinForms` - WinForms `TerminalControl` (SkiaSharp `SKControl`, IMM32 IME committed text).
- `XtermSharp.Net.Fonts.Universal` - default embedded universal font packs (bytes/manifests, no IO).

## Core engine (`XtermSharp.Net`)

```csharp
using System.Text;
using XtermSharp.Net;

var terminal = new Terminal(
    new TerminalDelegate(),
    new TerminalOptions { Cols = 120, Rows = 32, Scrollback = 5000 });

terminal.Feed(Encoding.UTF8.GetBytes("\x1b[1;32mhello\x1b[0m\r\n"));
string screen = terminal.ExportText(includeScrollback: true);
terminal.Resize(100, 40);
```

Notes:
- `Terminal` is not thread-safe; serialize `Feed`, `Resize`, and buffer reads.
- Terminal replies (DSR/DA/DECRQSS/mouse reports) are delivered via `ITerminalDelegate.Send`.

## Skia renderer (`XtermSharp.Net.Skia`)

```csharp
using XtermSharp.Net;
using XtermSharp.Net.Fonts.Universal;
using XtermSharp.Net.Skia.Fonts;
using XtermSharp.Net.Skia.Rendering;

var terminal = new Terminal(new TerminalOptions { Cols = 80, Rows = 24 });
var config = UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false);
using var renderer = new SkiaTerminalRenderer(config, fontSize: 14f);

var snapshot = new TerminalRenderSnapshot
{
    Colors = new TerminalColorContext { /* set palette/colors */ },
    BlinkOn = true,
};

// renderer.Render(skiaCanvas, terminal, snapshot);
```

## Avalonia control (`XtermSharp.Net.Avalonia`)

```csharp
using XtermSharp.Net;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.Avalonia.Controls;

var bridge = new TerminalBridge(new TerminalOptions { Cols = 120, Rows = 32 });
var control = new TerminalControl(bridge)
{
    FontFamily = "JetBrains Mono",
    FontSize = 14,
};

// bridge.Attach(transport); // ITerminalTransport (SSH/PTY/echo transport)
```

XAML (after package reference):

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:xterm="https://github.com/sokol-44/XtermSharp.Net">
  <xterm:TerminalControl x:Name="Terminal" FontFamily="JetBrains Mono" />
</Window>
```

## WinForms control (`XtermSharp.Net.WinForms`)

```csharp
using System.Windows.Forms;
using XtermSharp.Net;
using XtermSharp.Net.Bridge;
using XtermSharp.Net.WinForms.Controls;

var bridge = new TerminalBridge(new TerminalOptions { Cols = 120, Rows = 32 });
var control = new TerminalControl(bridge)
{
    Dock = DockStyle.Fill,
    FontFamily = "JetBrains Mono",
    FontSize = 14,
};

// bridge.Attach(transport); // ITerminalTransport (SSH/PTY/echo transport)
```

Notes:
- The WinForms package targets `net10.0-windows10.0.19041.0` (Windows 10 2004+).
- `Ctrl+Shift+C/V`, `Shift+Insert`, right-click paste-on-selection and selection auto-copy are supported.
- IME MVP handles committed `GCS_RESULTSTR` text; inline preedit overlay is a follow-up.

## Universal fonts (`XtermSharp.Net.Fonts.Universal`)

```csharp
using XtermSharp.Net.Fonts.Universal;

var primary = UniversalTerminalFonts.Primary;          // TerminalFontSource
var fallbacks = UniversalTerminalFonts.FallbackPacks;  // IReadOnlyList<TerminalFontPack>
var config = UniversalTerminalFonts.CreateDefaultConfiguration(useOsFallback: false);
```

The package embeds default font assets and license/manifest metadata (no disk IO).

## Package info API (`LibraryInfo`) - all packages

All 4 packages expose the same type name and structure: `LibraryInfo`.

- `XtermSharp.Net.LibraryInfo`
- `XtermSharp.Net.Skia.LibraryInfo`
- `XtermSharp.Net.Avalonia.LibraryInfo`
- `XtermSharp.Net.Fonts.Universal.LibraryInfo`

### Common fields

- `PackageId` - NuGet package id
- `Version` - package/informational version (MinVer)
- `InformationalVersion` - full informational version
- `GitCommitShort` - short git commit hash (8 chars) when available, otherwise empty
- `AssemblyVersion` - assembly version
- `Url` - project/package URL
- `RepositoryUrl` - source repository URL
- `License` - SPDX license id (e.g. `MIT`)
- `Description` - package description
- `Authors` - authors
- `Copyright` - copyright
- `FrameworkDescription` - runtime framework description

### Methods

- `static LibraryInfo Get()` - returns package metadata object
- `string ToJson(bool indented = false)` - returns JSON string
- `ToString()` - returns compact JSON

### Example (object)

```csharp
using XtermSharp.Net;

var info = LibraryInfo.Get();
Console.WriteLine(info.PackageId);      // XtermSharp.Net
Console.WriteLine(info.Version);        // e.g. 0.2.17-alpha.0.1+abc12345
Console.WriteLine(info.GitCommitShort); // e.g. abc12345
Console.WriteLine(info.License);        // MIT
Console.WriteLine(info.Url);            // https://github.com/sokol-44/XtermSharp.Net
```

### Example (JSON)

```csharp
using XtermSharp.Net;

string json = LibraryInfo.Get().ToJson(indented: true);
Console.WriteLine(json);
```

Example JSON shape (values depend on build):

```json
{
  "packageId": "XtermSharp.Net",
  "version": "0.2.17-alpha.0.1+abc12345",
  "informationalVersion": "0.2.17-alpha.0.1+abc12345",
  "gitCommitShort": "abc12345",
  "assemblyVersion": "0.2.0.0",
  "url": "https://github.com/sokol-44/XtermSharp.Net",
  "repositoryUrl": "https://github.com/sokol-44/XtermSharp.Net",
  "license": "MIT",
  "description": "...",
  "authors": "Michał Sokołowski;Miguel de Icaza",
  "copyright": "Copyright (c) 2026 ...",
  "frameworkDescription": ".NET 8.0.x"
}
```

## Fonts.Universal extra: `Fonts` metadata

`XtermSharp.Net.Fonts.Universal.LibraryInfo` includes an additional `Fonts` object.

`Fonts` contains:
- `ManifestSchemaVersion`
- `Build` (`SourceDateEpoch`, `Tool`, `FontToolsVersion`, `Script`)
- `Packs` (list of font packs)

Each pack contains:
- `Name`, `Primary`, `Lazy`, `Status`
- `Fonts` (font assets)

Each font asset contains:
- `File`, `Family`, `Source`, `Version`, `Sha256`
- `License`, `LicenseFile`
- `Modified`
- `RfnSafeNote` (Reserved Font Name safety note)
- `SourceFile`, `SourceSha256` (when applicable)

### Example

```csharp
using XtermSharp.Net.Fonts.Universal;

var info = LibraryInfo.Get();
Console.WriteLine(info.PackageId); // XtermSharp.Net.Fonts.Universal

foreach (var pack in info.Fonts.Packs)
{
    Console.WriteLine($"{pack.Name} (primary={pack.Primary}, lazy={pack.Lazy}, status={pack.Status})");
    foreach (var font in pack.Fonts)
    {
        Console.WriteLine($"  - {font.Family} | {font.Version}");
        Console.WriteLine($"    license: {font.License} ({font.LicenseFile})");
        Console.WriteLine($"    modified: {font.Modified}; RFN: {font.RfnSafeNote}");
        Console.WriteLine($"    source: {font.Source}");
    }
}

string json = info.ToJson(indented: true); // includes fonts metadata
```

---

## API reference: XtermSharp.Net (core)

Public API surface (from `PublicAPI.Shipped.txt` + `PublicAPI.Unshipped.txt`).

### `XtermSharp.Net.BufferCell`

```text
XtermSharp.Net.BufferCell
XtermSharp.Net.BufferCell.Attribute.get -> int
XtermSharp.Net.BufferCell.BackgroundColorIndex.get -> int
XtermSharp.Net.BufferCell.BufferCell() -> void
XtermSharp.Net.BufferCell.Code.get -> int
XtermSharp.Net.BufferCell.Equals(XtermSharp.Net.BufferCell other) -> bool
XtermSharp.Net.BufferCell.ForegroundColorIndex.get -> int
XtermSharp.Net.BufferCell.IsEmpty.get -> bool
XtermSharp.Net.BufferCell.Text.get -> string!
XtermSharp.Net.BufferCell.Width.get -> int
override XtermSharp.Net.BufferCell.Equals(object? obj) -> bool
override XtermSharp.Net.BufferCell.GetHashCode() -> int
override XtermSharp.Net.BufferCell.ToString() -> string!
static XtermSharp.Net.BufferCell.operator !=(XtermSharp.Net.BufferCell left, XtermSharp.Net.BufferCell right) -> bool
static XtermSharp.Net.BufferCell.operator ==(XtermSharp.Net.BufferCell left, XtermSharp.Net.BufferCell right) -> bool
```

### `XtermSharp.Net.Color`

```text
XtermSharp.Net.Color
XtermSharp.Net.Color.Blue -> byte
XtermSharp.Net.Color.Color(byte red, byte green, byte blue) -> void
XtermSharp.Net.Color.Green -> byte
XtermSharp.Net.Color.Red -> byte
~static XtermSharp.Net.Color.DefaultAnsiColors -> System.Collections.Generic.List<XtermSharp.Net.Color>
~static XtermSharp.Net.Color.DefaultBackground -> XtermSharp.Net.Color
~static XtermSharp.Net.Color.DefaultForeground -> XtermSharp.Net.Color
```

### `XtermSharp.Net.CursorStyle`

```text
XtermSharp.Net.CursorStyle
XtermSharp.Net.CursorStyle.BlinkBlock = 0 -> XtermSharp.Net.CursorStyle
XtermSharp.Net.CursorStyle.BlinkUnderline = 2 -> XtermSharp.Net.CursorStyle
XtermSharp.Net.CursorStyle.BlinkingBar = 4 -> XtermSharp.Net.CursorStyle
XtermSharp.Net.CursorStyle.SteadyBar = 5 -> XtermSharp.Net.CursorStyle
XtermSharp.Net.CursorStyle.SteadyBlock = 1 -> XtermSharp.Net.CursorStyle
XtermSharp.Net.CursorStyle.SteadyUnderline = 3 -> XtermSharp.Net.CursorStyle
```

### `XtermSharp.Net.IBufferLine`

```text
XtermSharp.Net.IBufferLine
XtermSharp.Net.IBufferLine.IsWrapped.get -> bool
XtermSharp.Net.IBufferLine.Length.get -> int
XtermSharp.Net.IBufferLine.TranslateToString(bool trimRight = false, int startColumn = 0, int endColumn = -1) -> string!
XtermSharp.Net.IBufferLine.this[int column].get -> XtermSharp.Net.BufferCell
```

### `XtermSharp.Net.ITerminalBuffer`

```text
XtermSharp.Net.ITerminalBuffer
XtermSharp.Net.ITerminalBuffer.Cols.get -> int
XtermSharp.Net.ITerminalBuffer.CursorX.get -> int
XtermSharp.Net.ITerminalBuffer.CursorY.get -> int
XtermSharp.Net.ITerminalBuffer.GetCell(int column, int row) -> XtermSharp.Net.BufferCell
XtermSharp.Net.ITerminalBuffer.GetLine(int lineIndex) -> XtermSharp.Net.IBufferLine!
XtermSharp.Net.ITerminalBuffer.HasScrollback.get -> bool
XtermSharp.Net.ITerminalBuffer.IsAlternateBuffer.get -> bool
XtermSharp.Net.ITerminalBuffer.IsCursorInViewport.get -> bool
XtermSharp.Net.ITerminalBuffer.Rows.get -> int
XtermSharp.Net.ITerminalBuffer.ScrollbackCount.get -> int
XtermSharp.Net.ITerminalBuffer.TranslateLineToString(int lineIndex, bool trimRight = false, int startColumn = 0, int endColumn = -1) -> string!
XtermSharp.Net.ITerminalBuffer.ViewportY.get -> int
```

### `XtermSharp.Net.ITerminalDelegate`

```text
XtermSharp.Net.ITerminalDelegate
XtermSharp.Net.ITerminalDelegate.IsProcessTrusted() -> bool
~XtermSharp.Net.ITerminalDelegate.Send(byte[] data) -> void
~XtermSharp.Net.ITerminalDelegate.SetTerminalIconTitle(XtermSharp.Net.Terminal source, string title) -> void
~XtermSharp.Net.ITerminalDelegate.SetTerminalTitle(XtermSharp.Net.Terminal source, string title) -> void
~XtermSharp.Net.ITerminalDelegate.ShowCursor(XtermSharp.Net.Terminal source) -> void
~XtermSharp.Net.ITerminalDelegate.SizeChanged(XtermSharp.Net.Terminal source) -> void
~XtermSharp.Net.ITerminalDelegate.WindowCommand(XtermSharp.Net.Terminal source, XtermSharp.Net.WindowManipulationCommand command, params int[] args) -> string
```

### `XtermSharp.Net.ITerminalOutputSink`

```text
XtermSharp.Net.ITerminalOutputSink
XtermSharp.Net.ITerminalOutputSink.Write(System.ReadOnlySpan<byte> data) -> void
```

### `XtermSharp.Net.ITerminalTransport`

```text
XtermSharp.Net.ITerminalTransport
XtermSharp.Net.ITerminalTransport.DataReceived -> System.Action<System.ReadOnlyMemory<byte>>?
XtermSharp.Net.ITerminalTransport.Disconnected -> System.Action?
XtermSharp.Net.ITerminalTransport.Resize(int columns, int rows, int widthPixels, int heightPixels) -> void
XtermSharp.Net.ITerminalTransport.Send(System.ReadOnlySpan<byte> userInput) -> void
```

### `XtermSharp.Net.LibraryInfo`

```text
XtermSharp.Net.LibraryInfo
XtermSharp.Net.LibraryInfo.AssemblyVersion.get -> string!
XtermSharp.Net.LibraryInfo.Authors.get -> string!
XtermSharp.Net.LibraryInfo.Copyright.get -> string!
XtermSharp.Net.LibraryInfo.Description.get -> string!
XtermSharp.Net.LibraryInfo.FrameworkDescription.get -> string!
XtermSharp.Net.LibraryInfo.GitCommitShort.get -> string!
XtermSharp.Net.LibraryInfo.InformationalVersion.get -> string!
XtermSharp.Net.LibraryInfo.License.get -> string!
XtermSharp.Net.LibraryInfo.PackageId.get -> string!
XtermSharp.Net.LibraryInfo.RepositoryUrl.get -> string!
XtermSharp.Net.LibraryInfo.ToJson(bool indented = false) -> string!
XtermSharp.Net.LibraryInfo.Url.get -> string!
XtermSharp.Net.LibraryInfo.Version.get -> string!
override XtermSharp.Net.LibraryInfo.ToString() -> string!
static XtermSharp.Net.LibraryInfo.Get() -> XtermSharp.Net.LibraryInfo!
```

### `XtermSharp.Net.MouseMode`

```text
XtermSharp.Net.MouseMode
XtermSharp.Net.MouseMode.AnyEvent = 4 -> XtermSharp.Net.MouseMode
XtermSharp.Net.MouseMode.ButtonEventTracking = 3 -> XtermSharp.Net.MouseMode
XtermSharp.Net.MouseMode.Off = 0 -> XtermSharp.Net.MouseMode
XtermSharp.Net.MouseMode.VT200 = 2 -> XtermSharp.Net.MouseMode
XtermSharp.Net.MouseMode.X10 = 1 -> XtermSharp.Net.MouseMode
```

### `XtermSharp.Net.MouseProtocolEncoding`

```text
XtermSharp.Net.MouseProtocolEncoding
XtermSharp.Net.MouseProtocolEncoding.SGR = 2 -> XtermSharp.Net.MouseProtocolEncoding
XtermSharp.Net.MouseProtocolEncoding.URXVT = 3 -> XtermSharp.Net.MouseProtocolEncoding
XtermSharp.Net.MouseProtocolEncoding.UTF8 = 1 -> XtermSharp.Net.MouseProtocolEncoding
XtermSharp.Net.MouseProtocolEncoding.X10 = 0 -> XtermSharp.Net.MouseProtocolEncoding
```

### `XtermSharp.Net.SearchService`

```text
XtermSharp.Net.SearchService
XtermSharp.Net.SearchService.Invalidate() -> void
XtermSharp.Net.SearchService.Invalidated -> System.Action<XtermSharp.Net.SearchService, string>
~XtermSharp.Net.SearchService.SearchService(XtermSharp.Net.Terminal terminal) -> void
```

### `XtermSharp.Net.SelectionService`

```text
XtermSharp.Net.SelectionService
XtermSharp.Net.SelectionService.Active.get -> bool
XtermSharp.Net.SelectionService.Active.set -> void
XtermSharp.Net.SelectionService.DragExtend(int row, int col) -> void
XtermSharp.Net.SelectionService.End.get -> System.Drawing.Point
XtermSharp.Net.SelectionService.SelectAll() -> void
XtermSharp.Net.SelectionService.SelectNone() -> void
XtermSharp.Net.SelectionService.SelectRow(int row) -> void
XtermSharp.Net.SelectionService.SelectWordOrExpression(int col, int row) -> void
XtermSharp.Net.SelectionService.SelectionChanged -> System.Action
XtermSharp.Net.SelectionService.SetSoftStart(int row, int col) -> void
XtermSharp.Net.SelectionService.ShiftExtend(int row, int col) -> void
XtermSharp.Net.SelectionService.Start.get -> System.Drawing.Point
XtermSharp.Net.SelectionService.StartSelection() -> void
XtermSharp.Net.SelectionService.StartSelection(int row, int col) -> void
~XtermSharp.Net.SelectionService.GetSelectedText() -> string
~XtermSharp.Net.SelectionService.SelectionService(XtermSharp.Net.Terminal terminal) -> void
```

### `XtermSharp.Net.Terminal`

```text
XtermSharp.Net.Terminal
XtermSharp.Net.Terminal.Allow80To132.get -> bool
XtermSharp.Net.Terminal.ApplicationCursor.get -> bool
XtermSharp.Net.Terminal.ApplicationKeypad.get -> bool
XtermSharp.Net.Terminal.Backspace() -> void
XtermSharp.Net.Terminal.BellEvent -> System.Action<XtermSharp.Net.Terminal>
XtermSharp.Net.Terminal.BracketedPasteMode.get -> bool
XtermSharp.Net.Terminal.CarriageReturn() -> void
XtermSharp.Net.Terminal.ClearUpdateRange() -> void
XtermSharp.Net.Terminal.ClipboardQuery -> System.Action<XtermSharp.Net.Terminal, string>
XtermSharp.Net.Terminal.ClipboardWrite -> System.Action<XtermSharp.Net.Terminal, string>
XtermSharp.Net.Terminal.ColorVersion.get -> int
XtermSharp.Net.Terminal.Cols.get -> int
XtermSharp.Net.Terminal.CurAttr -> int
XtermSharp.Net.Terminal.CursorBackward(int cols) -> void
XtermSharp.Net.Terminal.CursorBackwardTab(int tabs) -> void
XtermSharp.Net.Terminal.CursorCharAbsolute(int col) -> void
XtermSharp.Net.Terminal.CursorDown(int rows) -> void
XtermSharp.Net.Terminal.CursorForward(int cols) -> void
XtermSharp.Net.Terminal.CursorHidden.get -> bool
XtermSharp.Net.Terminal.CursorStyle.get -> XtermSharp.Net.CursorStyle
XtermSharp.Net.Terminal.CursorStyleChanged -> System.Action<XtermSharp.Net.Terminal, XtermSharp.Net.CursorStyle>
XtermSharp.Net.Terminal.CursorUp(int rows) -> void
XtermSharp.Net.Terminal.DataEmitted -> System.Action<XtermSharp.Net.Terminal, string>
XtermSharp.Net.Terminal.DeleteChars(int charsToDelete) -> void
XtermSharp.Net.Terminal.DeleteColumn(int columns) -> void
XtermSharp.Net.Terminal.EmitLineFeed() -> void
XtermSharp.Net.Terminal.EncodeMouseButton(int button, bool release, bool shift, bool meta, bool control) -> int
XtermSharp.Net.Terminal.Feed(nint data, int len) -> void
XtermSharp.Net.Terminal.GetUpdateRange(out int startY, out int endY) -> void
XtermSharp.Net.Terminal.InsertColumn(int columns) -> void
XtermSharp.Net.Terminal.InsertMode -> bool
XtermSharp.Net.Terminal.LineFeed() -> void
XtermSharp.Net.Terminal.LineFeedBasic() -> void
XtermSharp.Net.Terminal.LineFeedEvent -> System.Action<XtermSharp.Net.Terminal>
XtermSharp.Net.Terminal.MarginMode.get -> bool
XtermSharp.Net.Terminal.MatchColor(int r1, int g1, int b1) -> int
XtermSharp.Net.Terminal.MouseMode.get -> XtermSharp.Net.MouseMode
XtermSharp.Net.Terminal.MouseProtocol.get -> XtermSharp.Net.MouseProtocolEncoding
XtermSharp.Net.Terminal.NextLine() -> void
XtermSharp.Net.Terminal.OriginMode.get -> bool
XtermSharp.Net.Terminal.ProtectMode -> bool
XtermSharp.Net.Terminal.Refresh(int startRow, int endRow) -> void
XtermSharp.Net.Terminal.Resize(int cols, int rows) -> void
XtermSharp.Net.Terminal.RestoreCursor() -> void
XtermSharp.Net.Terminal.RestrictCursor(bool limitCols = true) -> void
XtermSharp.Net.Terminal.ReverseWraparound.get -> bool
XtermSharp.Net.Terminal.Rows.get -> int
XtermSharp.Net.Terminal.SaveCursor() -> void
XtermSharp.Net.Terminal.SavedCols.get -> int
XtermSharp.Net.Terminal.ScrollLines(int disp, bool suppressScrollEvent = false) -> void
XtermSharp.Net.Terminal.Scrolled -> System.Action<XtermSharp.Net.Terminal, int>
XtermSharp.Net.Terminal.SendEvent(int buttonFlags, int x, int y) -> void
XtermSharp.Net.Terminal.SendFocus.get -> bool
XtermSharp.Net.Terminal.SendMouseMotion(int buttonFlags, int x, int y) -> void
XtermSharp.Net.Terminal.SetCursor(int col, int row) -> void
XtermSharp.Net.Terminal.SetCursorStyle(XtermSharp.Net.CursorStyle style) -> void
XtermSharp.Net.Terminal.SetScrollRegion(int top, int bottom) -> void
XtermSharp.Net.Terminal.ShowCursor() -> void
XtermSharp.Net.Terminal.SoftReset() -> void
XtermSharp.Net.Terminal.Vt52Mode -> bool
XtermSharp.Net.Terminal.Wraparound.get -> bool
~XtermSharp.Net.Terminal.Answerback.get -> string
~XtermSharp.Net.Terminal.Answerback.set -> void
~XtermSharp.Net.Terminal.BackgroundOverride.get -> XtermSharp.Net.Color
~XtermSharp.Net.Terminal.Buffer.get -> XtermSharp.Net.ITerminalBuffer
~XtermSharp.Net.Terminal.Charset.get -> System.Collections.Generic.Dictionary<byte, string>
~XtermSharp.Net.Terminal.Charset.set -> void
~XtermSharp.Net.Terminal.CurrentHyperlink -> string
~XtermSharp.Net.Terminal.CursorOverride.get -> XtermSharp.Net.Color
~XtermSharp.Net.Terminal.Delegate.get -> XtermSharp.Net.ITerminalDelegate
~XtermSharp.Net.Terminal.Diagnostics.get -> XtermSharp.Net.TerminalDiagnostics
~XtermSharp.Net.Terminal.Error(string txt, params object[] args) -> void
~XtermSharp.Net.Terminal.ExportText(bool includeScrollback) -> string
~XtermSharp.Net.Terminal.Feed(byte[] data) -> void
~XtermSharp.Net.Terminal.Feed(byte[] data, int len) -> void
~XtermSharp.Net.Terminal.Feed(string text) -> void
~XtermSharp.Net.Terminal.ForegroundOverride.get -> XtermSharp.Net.Color
~XtermSharp.Net.Terminal.GetDiagnosticSnapshot(int tailLines = 200) -> XtermSharp.Net.TerminalDiagnosticSnapshot
~XtermSharp.Net.Terminal.IconTitle.get -> string
~XtermSharp.Net.Terminal.Log(string text, params object[] args) -> void
~XtermSharp.Net.Terminal.Options.get -> XtermSharp.Net.TerminalOptions
~XtermSharp.Net.Terminal.Palette.get -> XtermSharp.Net.Color[]
~XtermSharp.Net.Terminal.SendResponse(params object[] args) -> void
~XtermSharp.Net.Terminal.SendResponse(string txt) -> void
~XtermSharp.Net.Terminal.Terminal(XtermSharp.Net.ITerminalDelegate terminalDelegate = null, XtermSharp.Net.TerminalOptions options = null) -> void
~XtermSharp.Net.Terminal.Title.get -> string
~XtermSharp.Net.Terminal.WriteDiagnosticSnapshot(string path, int tailLines = 200) -> void
~static XtermSharp.Net.Terminal.GetEnvironmentVariables(string termName = null) -> string[]
```

### `XtermSharp.Net.TerminalDelegate`

```text
XtermSharp.Net.TerminalDelegate
XtermSharp.Net.TerminalDelegate.TerminalDelegate() -> void
virtual XtermSharp.Net.TerminalDelegate.IsProcessTrusted() -> bool
~virtual XtermSharp.Net.TerminalDelegate.Send(byte[] data) -> void
~virtual XtermSharp.Net.TerminalDelegate.SetTerminalIconTitle(XtermSharp.Net.Terminal source, string title) -> void
~virtual XtermSharp.Net.TerminalDelegate.SetTerminalTitle(XtermSharp.Net.Terminal source, string title) -> void
~virtual XtermSharp.Net.TerminalDelegate.ShowCursor(XtermSharp.Net.Terminal source) -> void
~virtual XtermSharp.Net.TerminalDelegate.SizeChanged(XtermSharp.Net.Terminal source) -> void
~virtual XtermSharp.Net.TerminalDelegate.WindowCommand(XtermSharp.Net.Terminal source, XtermSharp.Net.WindowManipulationCommand command, int[] args) -> string
```

### `XtermSharp.Net.TerminalDiagnosticSnapshot`

```text
XtermSharp.Net.TerminalDiagnosticSnapshot
XtermSharp.Net.TerminalDiagnosticSnapshot.CapturedUtc.get -> System.DateTimeOffset
XtermSharp.Net.TerminalDiagnosticSnapshot.Cols.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.CursorX.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.CursorY.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.EraseInDisplayCount.get -> long
XtermSharp.Net.TerminalDiagnosticSnapshot.EraseInLineCount.get -> long
XtermSharp.Net.TerminalDiagnosticSnapshot.IsAlternateBuffer.get -> bool
XtermSharp.Net.TerminalDiagnosticSnapshot.ReflowCount.get -> long
XtermSharp.Net.TerminalDiagnosticSnapshot.ResizeCount.get -> long
XtermSharp.Net.TerminalDiagnosticSnapshot.Rows.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.ScrollBottom.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.ScrollCount.get -> long
XtermSharp.Net.TerminalDiagnosticSnapshot.ScrollTop.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.ScrollbackCount.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.Tail.get -> System.Collections.Generic.IReadOnlyList<string!>!
XtermSharp.Net.TerminalDiagnosticSnapshot.TerminalDiagnosticSnapshot(System.DateTimeOffset capturedUtc, int cols, int rows, int cursorX, int cursorY, int yBase, int yDisp, int scrollTop, int scrollBottom, bool isAlternateBuffer, int scrollbackCount, long resizeCount, long reflowCount, long eraseInDisplayCount, long eraseInLineCount, long scrollCount, System.Collections.Generic.IReadOnlyList<string!>! tail) -> void
XtermSharp.Net.TerminalDiagnosticSnapshot.YBase.get -> int
XtermSharp.Net.TerminalDiagnosticSnapshot.YDisp.get -> int
```

### `XtermSharp.Net.TerminalDiagnostics`

```text
XtermSharp.Net.TerminalDiagnostics
XtermSharp.Net.TerminalDiagnostics.EraseInDisplayCount.get -> long
XtermSharp.Net.TerminalDiagnostics.EraseInLineCount.get -> long
XtermSharp.Net.TerminalDiagnostics.Record(string! source, string! message) -> void
XtermSharp.Net.TerminalDiagnostics.ReflowCount.get -> long
XtermSharp.Net.TerminalDiagnostics.ResizeCount.get -> long
XtermSharp.Net.TerminalDiagnostics.RingCapacity.get -> int
XtermSharp.Net.TerminalDiagnostics.ScrollCount.get -> long
XtermSharp.Net.TerminalDiagnostics.Tail(int count = 200) -> System.Collections.Generic.IReadOnlyList<string!>!
XtermSharp.Net.TerminalDiagnostics.TerminalDiagnostics(int capacity = 500) -> void
```

### `XtermSharp.Net.TerminalOptions`

```text
XtermSharp.Net.TerminalOptions
XtermSharp.Net.TerminalOptions.AllowOsc52Read -> bool
XtermSharp.Net.TerminalOptions.AllowOsc52Write -> bool
XtermSharp.Net.TerminalOptions.Cols -> int
XtermSharp.Net.TerminalOptions.ConvertEol -> bool
XtermSharp.Net.TerminalOptions.CursorBlink -> bool
XtermSharp.Net.TerminalOptions.CursorStyle -> XtermSharp.Net.CursorStyle
XtermSharp.Net.TerminalOptions.EnableLogging -> bool
XtermSharp.Net.TerminalOptions.LinkHandling -> bool
XtermSharp.Net.TerminalOptions.Rows -> int
XtermSharp.Net.TerminalOptions.ScreenReaderMode -> bool
XtermSharp.Net.TerminalOptions.Scrollback.get -> int?
XtermSharp.Net.TerminalOptions.Scrollback.init -> void
XtermSharp.Net.TerminalOptions.TabStopWidth.get -> int?
XtermSharp.Net.TerminalOptions.TabStopWidth.init -> void
XtermSharp.Net.TerminalOptions.TerminalOptions() -> void
~XtermSharp.Net.TerminalOptions.Answerback -> string
~XtermSharp.Net.TerminalOptions.TermName -> string
```

### `XtermSharp.Net.WindowManipulationCommand`

```text
XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.BringToFront = 4 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.DeiconifyWindow = 0 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.IconifyWindow = 1 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.MaximizeWindow = 9 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.MaximizeWindowHorizontally = 11 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.MaximizeWindowVertically = 10 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.MoveWindowTo = 2 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.RefreshWindow = 6 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportCellSizeInPixels = 20 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportIconLabel = 23 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportScreenSizeCharacters = 22 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportSizeOfScreenInPixels = 19 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportTerminalPosition = 16 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportTerminalState = 15 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportTextAreaCharacters = 21 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportTextAreaPosition = 17 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReportWindowTitle = 24 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ReporttextAreaPixelDimension = 18 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ResizeTo = 7 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ResizeToLines = 25 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ResizeWindowTo = 3 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.RestoreMaximizedWindow = 8 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.SendToBack = 5 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.SwitchToFullScreen = 13 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.ToggleFullScreen = 14 -> XtermSharp.Net.WindowManipulationCommand
XtermSharp.Net.WindowManipulationCommand.UndoFullScreen = 12 -> XtermSharp.Net.WindowManipulationCommand
```


## API reference: XtermSharp.Net.Skia

Public API surface (from `PublicAPI.Shipped.txt` + `PublicAPI.Unshipped.txt`).

### `XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration`

```text
XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration
XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration.FallbackPacks.get -> System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalFontPack!>!
XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration.Options.get -> XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions!
XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration.Primary.get -> XtermSharp.Net.Skia.Fonts.TerminalFontSource!
XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration.TerminalFontConfiguration(XtermSharp.Net.Skia.Fonts.TerminalFontSource! primary, System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalFontPack!>? fallbackPacks = null, XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions? options = null) -> void
```

### `XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions`

```text
XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions
XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions.MaxFontBytes.get -> int
XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions.MaxFontBytes.init -> void
XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions.TerminalFontFallbackOptions() -> void
XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions.UseOsFallback.get -> bool
XtermSharp.Net.Skia.Fonts.TerminalFontFallbackOptions.UseOsFallback.init -> void
```

### `XtermSharp.Net.Skia.Fonts.TerminalFontPack`

```text
XtermSharp.Net.Skia.Fonts.TerminalFontPack
XtermSharp.Net.Skia.Fonts.TerminalFontPack.IsPrimary.get -> bool
XtermSharp.Net.Skia.Fonts.TerminalFontPack.Name.get -> string!
XtermSharp.Net.Skia.Fonts.TerminalFontPack.Ranges.get -> System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange>!
XtermSharp.Net.Skia.Fonts.TerminalFontPack.Sources.get -> System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalFontSource!>!
XtermSharp.Net.Skia.Fonts.TerminalFontPack.TerminalFontPack(string! name, System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalFontSource!>! sources, bool isPrimary = false, System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange>? ranges = null) -> void
```

### `XtermSharp.Net.Skia.Fonts.TerminalFontSource`

```text
XtermSharp.Net.Skia.Fonts.TerminalFontSource
static XtermSharp.Net.Skia.Fonts.TerminalFontSource.FromBytes(System.ReadOnlyMemory<byte> bytes) -> XtermSharp.Net.Skia.Fonts.TerminalFontSource!
static XtermSharp.Net.Skia.Fonts.TerminalFontSource.FromStreamFactory(System.Func<System.IO.Stream!>! streamFactory) -> XtermSharp.Net.Skia.Fonts.TerminalFontSource!
```

### `XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange`

```text
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.Contains(int codePoint) -> bool
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.End.get -> int
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.Equals(XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange other) -> bool
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.Start.get -> int
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.TerminalUnicodeRange() -> void
XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.TerminalUnicodeRange(int start, int end) -> void
override XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.Equals(object? obj) -> bool
override XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.GetHashCode() -> int
static XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.operator !=(XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange left, XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange right) -> bool
static XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange.operator ==(XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange left, XtermSharp.Net.Skia.Fonts.TerminalUnicodeRange right) -> bool
```

### `XtermSharp.Net.Skia.LibraryInfo`

```text
XtermSharp.Net.Skia.LibraryInfo
XtermSharp.Net.Skia.LibraryInfo.AssemblyVersion.get -> string!
XtermSharp.Net.Skia.LibraryInfo.Authors.get -> string!
XtermSharp.Net.Skia.LibraryInfo.Copyright.get -> string!
XtermSharp.Net.Skia.LibraryInfo.Description.get -> string!
XtermSharp.Net.Skia.LibraryInfo.FrameworkDescription.get -> string!
XtermSharp.Net.Skia.LibraryInfo.GitCommitShort.get -> string!
XtermSharp.Net.Skia.LibraryInfo.InformationalVersion.get -> string!
XtermSharp.Net.Skia.LibraryInfo.License.get -> string!
XtermSharp.Net.Skia.LibraryInfo.PackageId.get -> string!
XtermSharp.Net.Skia.LibraryInfo.RepositoryUrl.get -> string!
XtermSharp.Net.Skia.LibraryInfo.ToJson(bool indented = false) -> string!
XtermSharp.Net.Skia.LibraryInfo.Url.get -> string!
XtermSharp.Net.Skia.LibraryInfo.Version.get -> string!
override XtermSharp.Net.Skia.LibraryInfo.ToString() -> string!
static XtermSharp.Net.Skia.LibraryInfo.Get() -> XtermSharp.Net.Skia.LibraryInfo!
```

### `XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer`

```text
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.BaselineOffset.get -> float
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.CellHeight.get -> float
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.CellWidth.get -> float
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.Dispose() -> void
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.FontSize.get -> float
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.LoadedFallbackSourceCount.get -> int
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.PrimaryHasGlyph(int codePoint) -> bool
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.Render(SkiaSharp.SKCanvas! canvas, XtermSharp.Net.Terminal! terminal, XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot! snapshot) -> void
XtermSharp.Net.Skia.Rendering.SkiaTerminalRenderer.SkiaTerminalRenderer(XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration! configuration, float fontSize) -> void
```

### `XtermSharp.Net.Skia.Rendering.TerminalColorContext`

```text
XtermSharp.Net.Skia.Rendering.TerminalColorContext
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Background.get -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Background.init -> void
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Cursor.get -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Cursor.init -> void
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Foreground.get -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Foreground.init -> void
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Palette.get -> SkiaSharp.SKColor[]!
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Palette.init -> void
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Resolve(int index, bool isForeground) -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Selection.get -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalColorContext.Selection.init -> void
XtermSharp.Net.Skia.Rendering.TerminalColorContext.TerminalColorContext() -> void
```

### `XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot`

```text
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.BlinkOn.get -> bool
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.BlinkOn.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.Colors.get -> XtermSharp.Net.Skia.Rendering.TerminalColorContext!
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.Colors.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.CurrentSearchMatchIndex.get -> int
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.CurrentSearchMatchIndex.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SearchCurrentColor.get -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SearchCurrentColor.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SearchHighlights.get -> System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyList<(int Row, int StartCol, int EndCol)>!>!
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SearchHighlights.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SearchMatchColor.get -> SkiaSharp.SKColor
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SearchMatchColor.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SelectionActive.get -> bool
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SelectionActive.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SelectionEnd.get -> (int Row, int Col)
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SelectionEnd.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SelectionStart.get -> (int Row, int Col)
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.SelectionStart.init -> void
XtermSharp.Net.Skia.Rendering.TerminalRenderSnapshot.TerminalRenderSnapshot() -> void
```


## API reference: XtermSharp.Net.Avalonia

Public API surface (from `PublicAPI.Shipped.txt` + `PublicAPI.Unshipped.txt`).

### `XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo`

```text
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Deconstruct(out int Index, out int Total) -> void
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Equals(XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo other) -> bool
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Index.get -> int
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Index.init -> void
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.SearchMatchInfo() -> void
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.SearchMatchInfo(int Index, int Total) -> void
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Total.get -> int
XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Total.init -> void
override XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.GetHashCode() -> int
static XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.operator !=(XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo left, XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo right) -> bool
static XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.operator ==(XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo left, XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo right) -> bool
~override XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.Equals(object obj) -> bool
~override XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo.ToString() -> string
```

### `XtermSharp.Net.Avalonia.Bridge.TerminalBridge`

```text
XtermSharp.Net.Avalonia.Bridge.TerminalBridge
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.AcquireLock() -> object!
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.Attach(XtermSharp.Net.ITerminalTransport! transport) -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.BellRang -> System.Action?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.ClearScrollback() -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.ClearSearch() -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.ClipboardQueryRequested -> System.Action<string!>?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.ClipboardWriteRequested -> System.Action<string!>?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.ConsumeDirty() -> bool
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.CurrentSearchMatch.get -> XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.Dispose() -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.FindNext() -> XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.FindPrevious() -> XtermSharp.Net.Avalonia.Bridge.SearchMatchInfo?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.GetSearchHighlights() -> System.Collections.Generic.IReadOnlyList<System.Collections.Generic.IReadOnlyList<(int Row, int StartCol, int EndCol)>!>!
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.MarkBufferChanged() -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.MarkDirty() -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.NotifyViewportResized(int columns, int rows, int widthPixels, int heightPixels) -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.SearchText(string! text) -> int
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.SendClipboardQueryResponse(string! selection, string? text) -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.SendUserInput(System.ReadOnlySpan<byte> utf8OrVtBytes) -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.StateChanged -> System.Action?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.Terminal.get -> XtermSharp.Net.Terminal!
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.TerminalBridge() -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.TerminalBridge(XtermSharp.Net.ITerminalTransport! transport) -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.TerminalBridge(XtermSharp.Net.TerminalOptions? options) -> void
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.TitleChanged -> System.Action<string!>?
XtermSharp.Net.Avalonia.Bridge.TerminalBridge.Write(System.ReadOnlySpan<byte> data) -> void
```

### `XtermSharp.Net.Avalonia.Controls.TerminalControl`

```text
XtermSharp.Net.Avalonia.Controls.TerminalControl
XtermSharp.Net.Avalonia.Controls.TerminalControl.Bridge.get -> XtermSharp.Net.Avalonia.Bridge.TerminalBridge!
XtermSharp.Net.Avalonia.Controls.TerminalControl.CopySelectionAsync() -> System.Threading.Tasks.Task!
XtermSharp.Net.Avalonia.Controls.TerminalControl.FontFamily.get -> string!
XtermSharp.Net.Avalonia.Controls.TerminalControl.FontFamily.set -> void
XtermSharp.Net.Avalonia.Controls.TerminalControl.FontSize.get -> double
XtermSharp.Net.Avalonia.Controls.TerminalControl.FontSize.set -> void
XtermSharp.Net.Avalonia.Controls.TerminalControl.PasteAsync() -> System.Threading.Tasks.Task!
XtermSharp.Net.Avalonia.Controls.TerminalControl.ResolvedFontDescription.get -> string!
XtermSharp.Net.Avalonia.Controls.TerminalControl.SearchRequested -> System.Action?
XtermSharp.Net.Avalonia.Controls.TerminalControl.TerminalControl() -> void
XtermSharp.Net.Avalonia.Controls.TerminalControl.TerminalControl(XtermSharp.Net.Avalonia.Bridge.TerminalBridge! bridge) -> void
XtermSharp.Net.Avalonia.Controls.TerminalControl.ZoomRequested -> System.Action<int>?
override XtermSharp.Net.Avalonia.Controls.TerminalControl.Render(Avalonia.Media.DrawingContext! context) -> void
```

### `XtermSharp.Net.Avalonia.Fonts.FontCatalog`

```text
XtermSharp.Net.Avalonia.Fonts.FontCatalog
static XtermSharp.Net.Avalonia.Fonts.FontCatalog.BundledFamilies.get -> System.Collections.Generic.IReadOnlyList<string!>!
static XtermSharp.Net.Avalonia.Fonts.FontCatalog.Clear() -> void
static XtermSharp.Net.Avalonia.Fonts.FontCatalog.Register(string! family, System.Func<System.IO.Stream!>! streamFactory) -> void
static XtermSharp.Net.Avalonia.Fonts.FontCatalog.RegisterBundledFonts() -> void
static XtermSharp.Net.Avalonia.Fonts.FontCatalog.Resolve(string? family) -> SkiaSharp.SKTypeface?
static XtermSharp.Net.Avalonia.Fonts.FontCatalog.ResolveConfiguration(string? family, bool useOsFallback) -> (XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration! Configuration, string! SourceDescription)
```

### `XtermSharp.Net.Avalonia.Input.KeyMapper`

```text
XtermSharp.Net.Avalonia.Input.KeyMapper
static XtermSharp.Net.Avalonia.Input.KeyMapper.MapKey(Avalonia.Input.KeyEventArgs! e, bool applicationCursorKeys, bool applicationKeypad = false) -> byte[]?
static XtermSharp.Net.Avalonia.Input.KeyMapper.MapTextInput(string? text, Avalonia.Input.KeyModifiers modifiers) -> byte[]?
```

### `XtermSharp.Net.Avalonia.LibraryInfo`

```text
XtermSharp.Net.Avalonia.LibraryInfo
XtermSharp.Net.Avalonia.LibraryInfo.AssemblyVersion.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.Authors.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.Copyright.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.Description.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.FrameworkDescription.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.GitCommitShort.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.InformationalVersion.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.License.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.PackageId.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.RepositoryUrl.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.ToJson(bool indented = false) -> string!
XtermSharp.Net.Avalonia.LibraryInfo.Url.get -> string!
XtermSharp.Net.Avalonia.LibraryInfo.Version.get -> string!
override XtermSharp.Net.Avalonia.LibraryInfo.ToString() -> string!
static XtermSharp.Net.Avalonia.LibraryInfo.Get() -> XtermSharp.Net.Avalonia.LibraryInfo!
```


## API reference: XtermSharp.Net.Fonts.Universal

Public API surface (from `PublicAPI.Shipped.txt` + `PublicAPI.Unshipped.txt`).

### `XtermSharp.Net.Fonts.Universal.FontBuildInfo`

```text
XtermSharp.Net.Fonts.Universal.FontBuildInfo
XtermSharp.Net.Fonts.Universal.FontBuildInfo.FontBuildInfo(string! sourceDateEpoch, string! tool, string! fontToolsVersion, string! script) -> void
XtermSharp.Net.Fonts.Universal.FontBuildInfo.FontToolsVersion.get -> string!
XtermSharp.Net.Fonts.Universal.FontBuildInfo.Script.get -> string!
XtermSharp.Net.Fonts.Universal.FontBuildInfo.SourceDateEpoch.get -> string!
XtermSharp.Net.Fonts.Universal.FontBuildInfo.Tool.get -> string!
```

### `XtermSharp.Net.Fonts.Universal.FontFileInfo`

```text
XtermSharp.Net.Fonts.Universal.FontFileInfo
XtermSharp.Net.Fonts.Universal.FontFileInfo.Family.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.File.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.FontFileInfo(string! file, string! family, string! source, string! version, string! sha256, string! license, string! licenseFile, bool modified, string! rfnSafeNote, string! sourceFile, string! sourceSha256) -> void
XtermSharp.Net.Fonts.Universal.FontFileInfo.License.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.LicenseFile.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.Modified.get -> bool
XtermSharp.Net.Fonts.Universal.FontFileInfo.RfnSafeNote.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.Sha256.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.Source.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.SourceFile.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.SourceSha256.get -> string!
XtermSharp.Net.Fonts.Universal.FontFileInfo.Version.get -> string!
```

### `XtermSharp.Net.Fonts.Universal.FontPackInfo`

```text
XtermSharp.Net.Fonts.Universal.FontPackInfo
XtermSharp.Net.Fonts.Universal.FontPackInfo.FontPackInfo(string! name, bool primary, bool lazy, string! status, System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Fonts.Universal.FontFileInfo!>! fonts) -> void
XtermSharp.Net.Fonts.Universal.FontPackInfo.Fonts.get -> System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Fonts.Universal.FontFileInfo!>!
XtermSharp.Net.Fonts.Universal.FontPackInfo.Lazy.get -> bool
XtermSharp.Net.Fonts.Universal.FontPackInfo.Name.get -> string!
XtermSharp.Net.Fonts.Universal.FontPackInfo.Primary.get -> bool
XtermSharp.Net.Fonts.Universal.FontPackInfo.Status.get -> string!
```

### `XtermSharp.Net.Fonts.Universal.FontsInfo`

```text
XtermSharp.Net.Fonts.Universal.FontsInfo
XtermSharp.Net.Fonts.Universal.FontsInfo.Build.get -> XtermSharp.Net.Fonts.Universal.FontBuildInfo!
XtermSharp.Net.Fonts.Universal.FontsInfo.ManifestSchemaVersion.get -> int
XtermSharp.Net.Fonts.Universal.FontsInfo.Packs.get -> System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Fonts.Universal.FontPackInfo!>!
```

### `XtermSharp.Net.Fonts.Universal.LibraryInfo`

```text
XtermSharp.Net.Fonts.Universal.LibraryInfo
XtermSharp.Net.Fonts.Universal.LibraryInfo.AssemblyVersion.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.Authors.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.Copyright.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.Description.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.Fonts.get -> XtermSharp.Net.Fonts.Universal.FontsInfo!
XtermSharp.Net.Fonts.Universal.LibraryInfo.FrameworkDescription.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.GitCommitShort.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.InformationalVersion.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.License.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.PackageId.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.RepositoryUrl.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.ToJson(bool indented = false) -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.Url.get -> string!
XtermSharp.Net.Fonts.Universal.LibraryInfo.Version.get -> string!
override XtermSharp.Net.Fonts.Universal.LibraryInfo.ToString() -> string!
static XtermSharp.Net.Fonts.Universal.LibraryInfo.Get() -> XtermSharp.Net.Fonts.Universal.LibraryInfo!
```

### `XtermSharp.Net.Fonts.Universal.UniversalTerminalFonts`

```text
XtermSharp.Net.Fonts.Universal.UniversalTerminalFonts
static XtermSharp.Net.Fonts.Universal.UniversalTerminalFonts.CreateDefaultConfiguration(bool useOsFallback = false) -> XtermSharp.Net.Skia.Fonts.TerminalFontConfiguration!
static XtermSharp.Net.Fonts.Universal.UniversalTerminalFonts.FallbackPacks.get -> System.Collections.Generic.IReadOnlyList<XtermSharp.Net.Skia.Fonts.TerminalFontPack!>!
static XtermSharp.Net.Fonts.Universal.UniversalTerminalFonts.Primary.get -> XtermSharp.Net.Skia.Fonts.TerminalFontSource!
```
