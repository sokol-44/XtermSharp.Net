# Task 5 verification: engine snapshot diff

Scope: prove that moving the vendored engine from `CsSshClient.net`
(`src/CsSshClient.Terminal/XtermEngine/`) into this repository
(`src/XtermSharp.Net/`) changed **only** namespaces, `using` directives,
accessibility modifiers, doc comments and the tracked contract work listed
below — not terminal behaviour.

## Method

Both trees were normalised per file before comparison:

1. drop blank lines;
2. drop comment lines (`//`, `/*`, `*`, `*/`, including `///` doc comments);
3. drop the file-scope `#nullable disable` provenance header;
4. rewrite `XtermSharp.Net` back to `XtermSharp` (namespace rename delta);
5. strip a leading `public`/`internal`/`private`/`protected` modifier
   (accessibility delta);
6. compare the remaining text case-sensitively.

Reproduction (PowerShell 7, from the `CsSshClient.net` repository root):

```powershell
$parent = 'src/CsSshClient.Terminal/XtermEngine'
$lib = 'src/XtermSharp.Net/src/XtermSharp.Net'
function Normalize([string] $path) {
  $out = foreach ($l in [IO.File]::ReadAllLines($path)) {
    $s = $l.Trim()
    if ($s -eq '' -or $s.StartsWith('//') -or $s.StartsWith('/*') -or
        $s.StartsWith('*') -or $s.StartsWith('*/') -or $s.StartsWith('#nullable')) { continue }
    ($s -replace 'XtermSharp\.Net', 'XtermSharp') -replace '^(public|internal|private|protected)\s+', ''
  }
  $out -join "`n"
}
Get-ChildItem -Recurse -Filter *.cs $parent | ForEach-Object {
  $rel = $_.FullName.Substring((Resolve-Path $parent).Path.Length).TrimStart('\')
  $same = (Normalize $_.FullName) -ceq (Normalize (Join-Path $lib $rel))
  '{0,-6} {1}' -f $(if ($same) { 'same' } else { 'diff' }), ($rel -replace '\\', '/')
}
```

## Result

38 vendored files compared: **26 identical**, **12 differ** (each delta
accounted for below), plus 5 newly authored files.

Identical after normalisation: `BufferSet`, `CharacterAttribute`, `CharData`,
`CharSets`, `CharWidth`, `Colors`, `ControlCodes`, `EscapeSequenceParser`,
`EscapeSequences`, `Line`, `LineFragment`, `MouseMode`, `MouseModeExensions`,
`MouseProtocolEncoding`, `ReadingBuffer`, `ReflowNarrower`, `ReflowStrategy`,
`ReflowWider`, `SearchService`, `WindowManipulationCommand`,
`InputHandlers/CsiCommandExtensions`, `InputHandlers/HyperlinkOscExtensions`,
`InputHandlers/TerminalModeSetExtensions`, `Renderer/Renderer`,
`Utils/CircularList`, `Utils/RuneExt`.

### Accounted for deltas

| File | Delta | Reason |
| --- | --- | --- |
| `Buffer.cs` | `class Buffer : ITerminalBuffer` + 13 explicit interface members | new read-only buffer contract (`Terminal.Buffer` returns `ITerminalBuffer`) |
| `BufferLine.cs` | `class BufferLine : IBufferLine` + 3 explicit interface members | new read-only line/cell contract |
| `ITerminalDelegate.cs` | `SimpleTerminalDelegate` → `TerminalDelegate`; doc comments | public-surface cleanup decided for the package |
| `SelectionService.cs` | `terminal.Buffer` → `terminal.ActiveBuffer` | `Terminal.Buffer` is now the read-only view; internal code needs the mutable buffer |
| `Terminal.cs` | `Buffer`/`Buffers` split into `ITerminalBuffer Buffer` + `internal Buffer ActiveBuffer` + `internal BufferSet Buffers`; internal `Buffer.`/`Buffer;` reads → `ActiveBuffer`; `Feed(byte[], int)`/`Feed(IntPtr, int)` no longer optional-parameter overloads (added `Feed(byte[])`); `ControlCodes` property internal | contract tightening + RS0026/RS0027 back-compat rules |
| `TerminalOptions.cs` | multi-declarator fields/enum members split one per line | per-member XML documentation |
| `InputHandlers/DECRQSS.cs` | `terminal.Buffer` → `terminal.ActiveBuffer` | as above |
| `InputHandlers/InputHandler.cs` | `terminal.Buffer` → `terminal.ActiveBuffer` | as above |
| `InputHandlers/TerminalBufferManipulationCommandExtensions.cs` | `terminal.Buffer` → `terminal.ActiveBuffer` | as above |
| `InputHandlers/TerminalColorOscExtensions.cs` | `using CsSshClient.Core.Services;` removed; 5 `DebugLog.Emit(DiagnosticLevel.Basic, …)` → `terminal.Log(…)` | removes the last dependency on the parent application; logging now honours `TerminalOptions.EnableLogging` |
| `InputHandlers/TerminalCommandExtensions.cs` | `terminal.Buffer` → `terminal.ActiveBuffer` | as above |
| `InputHandlers/TerminalStatusCommandExtensions.cs` | `terminal.Buffer` → `terminal.ActiveBuffer` | as above |

### Newly authored files

| File | Purpose |
| --- | --- |
| `BufferCell.cs` | immutable public cell snapshot (code point, width, packed SGR attribute) |
| `IBufferLine.cs` | read-only row contract (`Length`, `IsWrapped`, indexer, `TranslateToString`) |
| `ITerminalBuffer.cs` | read-only screen-buffer contract (`Cols`/`Rows`/scrollback/viewport/cursor, `GetLine`, `GetCell`) |
| `ITerminalOutputSink.cs` | host sink for bytes the terminal owes the remote side |
| `ITerminalTransport.cs` | transport-agnostic host pipe (`DataReceived`, `Disconnected`, `Send`, `Resize`) |

## Build gates

| Gate | Result |
| --- | --- |
| `dotnet build src/XtermSharp.Net/XtermSharp.Net.csproj -c Release` (`net8.0;net10.0`) | succeeded, 0 warnings, 0 errors |
| Trim/AOT analyzers (`IsTrimmable`, `IsAotCompatible`) | 0 warnings |
| `Microsoft.CodeAnalysis.PublicApiAnalyzers` 4.14.0 (`RS0016`/`RS0017`/`RS0026`/`RS0027`/`RS0036`) | clean; 235 symbols declared in `PublicAPI.Unshipped.txt` |
| `CS1591` (undocumented public member) | 0 |
| Avalonia / SkiaSharp / `CsSshClient.*` references | none (only provenance comments mention `CsSshClient`) |

## Deviations from the literal task wording

| Task wording | What was done instead | Why |
| --- | --- | --- |
| snapshot diff shows *only* namespaces, `using`s, accessibility and doc comments | 26 of 38 files match exactly; 12 also carry the contract work listed above (`ITerminalBuffer`/`IBufferLine` implementations, `Buffer`→`ActiveBuffer` split, `Feed` overload split, `DebugLog` removal) | the package must expose a read-only buffer and must not depend on the parent application; each delta is enumerated in the table above |
| `#nullable disable` only on unmodified vendored bodies | applied to all 38 vendored files; the 5 newly authored files are nullable-clean | the 12 modified files still contain oblivious upstream bodies, and annotating them would be a behavioural rewrite |
| `InternalAPI.Unshipped.txt` tracks `InternalsVisibleTo` symbols | file wired as `AdditionalFiles`, header only | the analyzer cannot see internal surface (see below) |
| all public members documented, zero `CS1591` | met | — |

## Known limitation

`Microsoft.CodeAnalysis.PublicApiAnalyzers` 4.14.0 enforces only the **public**
surface: it has no `InternalsVisibleTo` support (no such string in the analyzer
assembly) and no `api_surface` routing for internal files, so
`InternalAPI.Shipped.txt` / `InternalAPI.Unshipped.txt` are declared and wired as
`AdditionalFiles` but stay header-only until the analyzer supports internal
tracking. The internal surface consumed by `XtermSharp.Net.Avalonia`,
`XtermSharp.Net.Tests`, `XtermSharp.Net.Avalonia.Tests` and
`XtermSharp.Net.Fuzz` is instead pinned by `InternalsVisibleTo` plus the
conformance suite (Task 6).
