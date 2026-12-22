# Library usage

This document shows the basic public API usage for the `XtermSharp.Net` packages.

## Packages

- `XtermSharp.Net` - headless VT/xterm terminal engine (parser, buffers, state).
- `XtermSharp.Net.Skia` - framework-neutral SkiaSharp renderer/font fallback/cell-metric engine.
- `XtermSharp.Net.Avalonia` - Avalonia `TerminalControl` + bridge/input helpers.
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
using XtermSharp.Net.Avalonia.Bridge;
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
