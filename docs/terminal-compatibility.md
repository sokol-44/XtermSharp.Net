# Terminal compatibility

What the `XtermSharp.Net` engine actually implements, grouped by protocol area,
with the reply bytes it produces. Source of truth: `src/XtermSharp.Net/`
(`EscapeSequenceParser`, `InputHandlers/*`, `Terminal.cs`); the assertions behind
this matrix live in `tests/`.

Emulation target: **VT100 / VT102 / VT220 with xterm and xterm-256color
extensions**. The default `TerminalOptions.TermName` is `xterm`, which selects
xterm-style device attributes and colour behaviour.

Legend: `[x]` implemented · `[ ]` not implemented (request is logged as an
unknown sequence when `EnableLogging` is on, and otherwise ignored).

## 1. C0 / C1 controls

| Sequence | Effect |
| --- | --- |
| `BEL` (0x07) | `Terminal.BellEvent` |
| `ENQ` (0x05) | Sends `TerminalOptions.Answerback` when non-empty; ignored when empty (xterm default) |
| `BS` (0x08) | Backspace with left-margin/`X` floor guard |
| `HT` (0x09) | Next tab stop |
| `LF` (0x0A) | Line feed (honours `ConvertEol`) |
| `VT` (0x0B), `FF` (0x0C) | Line feed without carriage conversion |
| `CR` (0x0D) | Carriage return |
| `SO` (0x0E) / `SI` (0x0F) | G1 / G0 charset selection |
| `IND` (0x84), `NEL` (0x85), `HTS` (0x88) | 8-bit forms of `ESC D`, `ESC E`, `ESC H` |

Printable text is decoded as UTF-8; a stray byte that is not a valid
continuation prints U+FFFD and never acts as a C1 control.

## 2. ESC sequences

| Sequence | Effect |
| --- | --- |
| `ESC 7` / `ESC 8` | Save / restore cursor (DECSC / DECRC) |
| `ESC D` | Index |
| `ESC E` | Next line |
| `ESC H` | Horizontal tab set |
| `ESC M` | Reverse index |
| `ESC =` / `ESC >` | Application / numeric keypad |
| `ESC c` | Full reset (RIS) |
| `ESC n`, `ESC o`, `ESC \|`, `ESC }`, `ESC ~` | Locking shifts (G2/G3) |
| `ESC % @`, `ESC % G` | Default charset / UTF-8 selection |
| `ESC # 8` | DECALN screen alignment pattern |
| `ESC ( ) * + - . /` + designator | G0–G3 charset designation (DEC graphics, UK, etc.) |
| `ESC # 3/4/5/6` | Double-height / double-width line — **no-op stubs** (gap) |
| `ESC Z` | VT52 identify → `CSI ? 6 c` (VT52 submode only) |
| `ESC A/B/C/D/F/H/I/J/K` | VT52 cursor and erase commands (VT52 submode only) |
| `ESC <` | Leave VT52 mode |
| `ESC Y` | VT52 cursor addressing — **not implemented** (gap) |

## 3. CSI sequences

Cursor and addressing: `CUU A`, `CUD B`, `CUF C`, `CUB D`, `CNL E`, `CPL F`,
`CHA G`, `CUP H`, `HVP f`, `CHT I`, `CBT Z`, `VPA d`, `HPR a`, `VPR e`,
`DECSCUSR` (`SP q`), `DECOM` handling inside `CUP`/`HVP`.

Editing: `ICH @`, `IL L`, `DL M`, `DCH P`, `ECH X`, `SU S`, `SD T`, `ED J`
(0/1/2/3), `EL K` (0/1/2), `REP b`, `IRM` via `CSI 4 h`.

Margins and rectangles: `DECSTBM r`, `DECSLRM s` (only when `DECLRMM` is
enabled; otherwise `CSI s` saves the cursor), `DECIC ' }`, `DECDC ~`,
`DECSCA " q`, `DECFRA $ x`, `DECERA $ z`, `DECSERA $ {`, `DECCRA $ v`,
`DECRQCRA * y`.

Reports and attributes: `SGR m`, `DSR n`, `DA c`, `CSI t` window manipulation,
`DECRQSS` (DCS `$q`).

Not implemented: `DECRQM` (`CSI ? Ps $ p`), `XTVERSION` (`CSI > 0 q`),
`DECSED`/`DECSEL` selective erase (`CSI ? Ps J/K`), `DECSET 12` cursor blink
toggle (no-op), locator reporting (`DECELR`).

### Attributes (SGR)

`0` reset · `1` bold · `2` faint · `3` italic · `4` underline · `5`/`6` blink ·
`7` inverse · `8` invisible · `9` crossed-out · `21`/`22`/`23`/`24`/`25`/`27`/`28`/`29`
resets · `30–37`/`40–47` basic colours · `90–97`/`100–107` bright colours ·
`38;5;n` / `48;5;n` 256-colour · `38;2;r;g;b` / `48;2;r;g;b` truecolor mapped to
the nearest palette entry (`Terminal.MatchColor`, 256-colour ramp).

### DEC private modes (DECSET / DECRST)

| Mode | Meaning | Status |
| --- | --- | --- |
| `?1` | Application cursor keys | [x] |
| `?2` | ANSI mode (clears charsets, leaves VT52) | [x] |
| `?3` | DECCOLM 132/80 columns | [x] (needs `?40` permission) |
| `?4` | Insert mode (IRM) | [x] |
| `?5` | Reverse video | [x] |
| `?6` | Origin mode (DECOM), homes cursor | [x] |
| `?7` | Autowrap (DECAWM) | [x] |
| `?9` | X10 mouse reporting | [x] |
| `?20` | Newline mode (LNM), wired to `ConvertEol` | [x] |
| `?25` | Cursor visibility | [x] |
| `?40` | Allow 80 ↔ 132 columns | [x] |
| `?45` | Reverse wraparound | [x] |
| `?47`, `?1047` | Alternate screen buffer | [x] |
| `?1048` | Save / restore cursor | [x] |
| `?1049` | Alternate screen + cursor save | [x] |
| `?66` | Application keypad | [x] |
| `?69` | Left/right margin mode (DECLRMM) | [x] |
| `?1000`, `?1002`, `?1003` | VT200 / button-event / any-event mouse | [x] |
| `?1004` | Focus in/out reporting | [x] |
| `?1005`, `?1006`, `?1015` | UTF-8 / SGR / urxvt mouse encoding | [x] |
| `?2004` | Bracketed paste flag | [x] |
| `?12` | Cursor blink toggle | [ ] (no-op) |

## 4. OSC sequences

| OSC | Meaning | Notes |
| --- | --- | --- |
| `0` | Icon name + window title | raises title callbacks |
| `1` | Icon title | |
| `2` | Window title | |
| `4` | Set/query palette entry | `idx;spec` pairs, `?` queries; capped pair count |
| `8` | Hyperlink | tracks `Terminal.CurrentHyperlink`; parameters ignored, URI capped at 2048 chars |
| `10`, `11`, `12` | Set/query default fg / bg / cursor colour | `?` queries; 1–4 digit hex and `#RGB` forms |
| `52` | Clipboard set / query | gated, see security matrix |
| `104` | Reset palette entries | all when parameterless |
| `110`, `111`, `112` | Reset fg / bg / cursor colour | |
| `5`, `6`, `13`–`19`, `105`, `106`, `113`–`116` | X11 colour names and remaining colour targets | [ ] silent no-op |
| other ids | — | logged when `EnableLogging`, otherwise ignored |

X11 colour names (`red`, `rgb:…` outside the documented hex forms) are not
parsed.

## 5. DCS sequences

| Sequence | Meaning | Status |
| --- | --- | --- |
| `DCS $ q Pt ST` | DECRQSS status request | [x] for `"p`, `r`, `m`, `s`, ` q`; unknown → `DCS 0 $ r ST` |
| `DCS Pi ! ~ xxxx ST` | DECRQCRA checksum reply | [x] (gated by `IsProcessTrusted`) |
| `DCS + q`, `DCS + p` | Terminfo request / set | [ ] |
| `DECUDK` | User-defined keys | [ ] |

## 6. Device and window reports

Replies are produced only for the terminal name reported by
`TerminalOptions.TermName` (`xterm` by default):

| Request | Reply |
| --- | --- |
| `CSI c` (DA1) | `CSI ? 1 ; 2 c` for `xterm*`, `rxvt-unicode*`, `screen*`; `CSI ? 6 c` for `linux*`; no reply for other names |
| `CSI > c` (DA2) | `CSI > 61 ; 20 ; 1 c` (VT510, version 20, PC keyboard) |
| `CSI 5 n` | `CSI 0 n` |
| `CSI 6 n` | `CSI r ; c R` |
| `CSI ? 6 n` | `CSI ? r ; c ; 1 R` |
| `CSI ? 15 n` | `CSI ? 10 n` (printer ready) |
| `CSI ? 25 n` | `CSI ? 21 n` (UDKs locked) |
| `CSI ? 26 n` | `CSI ? 27 ; 1 ; 0 ; 0 n` (North American keyboard) |
| `CSI ? 55 n` | `CSI ? 53 n` (locator available) |
| `CSI ? 56 n` | `CSI ? 57 ; 1 n` (mouse locator) |
| `CSI ? 62 n` | `CSI 0 * {` (zero macro space) |
| `CSI ? 63 n` | `DCS id ! ~ 0000 ST` |
| `CSI ? 75 n` | `CSI ? 70 n` (no integrity errors) |
| `CSI ? 85 n` | `CSI ? 83 n` (single session) |
| `CSI ? 53 n` | no reply |
| `CSI 15 t` | `CSI 5 ; 768 ; 1024 t` (or delegate value) |
| `CSI 16 t` | `CSI 6 ; 16 ; 10 t` (or delegate value) |
| `CSI 18 t` | `CSI 8 ; rows ; cols t` (or delegate value) |
| `CSI 19 t` | `CSI 9 ; rows ; cols t` (or delegate value) |
| `CSI 20 t` | `OSC l <icon title> ST` |
| `CSI 21 t` | `OSC l <title> ST` |
| `CSI 22`/`23 t` | pops saved title / icon title |
| `CSI 8 ; rows ; cols t` | resize request through `WindowCommand`; the host applies it |
| `CSI > 0 q` (XTVERSION) | [ ] no reply |
| `CSI ? Ps $ p` (DECRQM) | [ ] no reply |

Mouse reports: `CSI M Cb Cx Cy` (X10/UTF-8), `CSI < b ; x ; y M|m` (SGR),
`CSI b ; x ; y M` (urxvt). Focus events: `CSI I` / `CSI O`.

## 7. `TerminalOptions` defaults and security policy

| Option | Default | Meaning |
| --- | --- | --- |
| `Cols` | 80 | Initial columns (engine minimum 2) |
| `Rows` | 25 | Initial rows (engine minimum 1) |
| `TermName` | `xterm` | Name used for DA1 selection |
| `Scrollback` | 1000 | Lines retained (0 disables; ignored by the alternate buffer) |
| `TabStopWidth` | 8 | Columns between tab stops |
| `ConvertEol` | `true` | LF also returns to column 0 (also driven by LNM `?20`) |
| `CursorBlink` | `false` | Initial blink preference; DECSCUSR wins afterwards |
| `CursorStyle` | `BlinkBlock` | Initial shape |
| `ScreenReaderMode` | `false` | Accepted, **not implemented** — see gaps |
| `EnableLogging` | `false` | Writes unhandled sequences to `Console` (hostile-stream hazard) |
| `AllowOsc52Write` | `false` | Remote may replace the local clipboard |
| `AllowOsc52Read` | `true` | Remote may query the clipboard |
| `Answerback` | `""` | Reply to `ENQ`; empty keeps ENQ silent |
| `LinkHandling` | `true` | OSC 8 hyperlink tracking |

Security posture:

- Clipboard writes from the remote side are **denied** by default; queries are
  answered only when allowed, with a 1 MiB decoded / ~1.4 M base64 character cap
  and strict base64 + UTF-8 validation.
- DECRQCRA (screen checksum) is answered only when
  `ITerminalDelegate.IsProcessTrusted()` returns `true`; `TerminalDelegate`
  returns `true` for headless hosts and the Avalonia bridge keeps that default,
  so a host with untrusted programs should override it.
- ODKU / DCS payloads are length-capped; unhandled sequences are silent unless
  the host opts into logging.
- The engine performs no I/O: clipboard access, window management and the wire
  are host responsibilities.

## 8. Version and platform compatibility

| Package | Target frameworks | Dependencies | Notes |
| --- | --- | --- | --- |
| `XtermSharp.Net` | `net8.0`, `net10.0` | `NStack.Core` 0.12.0 | trimmable, AOT-compatible, no UI/OS dependency |
| `XtermSharp.Net.Avalonia` | `net8.0`, `net10.0` | `XtermSharp.Net`, `Avalonia` 12.1.6, `Avalonia.Skia` 12.1.6 | Windows, Linux, macOS wherever Avalonia runs |

Test stack: xUnit v3 3.2.2 (`xunit.v3.mtp-off`) with `Avalonia.Headless.XUnit`
12.1.6; pixel assertions run against headless Skia (`UseHeadlessDrawing = false`).
Both target frameworks share one source tree; no `#if` is needed for terminal
behaviour.

## 9. Known gaps

Tracked for a later library release; none of them blocks the extraction:

- [ ] Double-width / double-height lines (`ESC # 3/4/5/6`) are no-op stubs.
- [ ] VT52 `ESC Y` cursor addressing; VT52 identify/other submode items are
      partially wired.
- [ ] X11 colour names and OSC 5/6/13–19/105/106/113–116.
- [ ] `DECRQM`, `XTVERSION`, selective erase (`DECSED`/`DECSEL`),
      `DECSET 12`, locator reporting (`DECELR`).
- [ ] Smooth (soft) scrolling; the engine always jump-scrolls.
- [ ] `ScreenReaderMode` is plumbed to `Terminal.EmitChar` (no-op) and
      `Terminal.EmitA11yTab`, which throws `NotImplementedException`; leave it
      disabled until both are implemented.
- [ ] Narrowing reflow can throw `IndexOutOfRangeException`
      (`ReflowNarrower`); reproducer in the extraction gap register
      (`todo-reflow-resize-crash.md`).
- [ ] DECSCUSR status report (`DECRQSS " q`) always answers block (`2 q`).
