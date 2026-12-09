# Security Policy

## Supported versions

The project is pre-1.0. Security fixes are shipped on the latest release line
and, where the fix is small, on the preceding one.

| Version | Supported |
| --- | --- |
| 0.1.x | Yes |
| < 0.1.0 | Not released |

Only packages published from this repository on NuGet.org
(`XtermSharp.Net`, `XtermSharp.Net.Avalonia`) are covered.

## Reporting a vulnerability

**Do not open a public issue, pull request or discussion for a suspected
vulnerability.**

Report it privately through GitHub's
[private vulnerability reporting](https://github.com/sokol-44/XtermSharp.Net/security/advisories/new)
(Security tab → *Report a vulnerability*). If that is unavailable, email
**sokol_44@wp.pl** with the subject prefix `[XtermSharp.Net security]`.

Please include:

- affected package and version (`XtermSharp.Net`, `XtermSharp.Net.Avalonia`, or
  both), target framework, and OS;
- the exact byte sequence, terminal output, or API call that triggers the issue;
- the observed result (exception type and stack trace, hang, memory growth,
  wrong terminal state) and the expected result;
- a minimal reproducer if you have one (a failing test is ideal).

You can expect an acknowledgement within 5 working days and an initial
assessment within 10 working days. Please allow time for a fix and coordinated
release before public disclosure; the advisory will credit you unless you ask
otherwise.

## Threat model and in-scope issues

The engine's input is **untrusted remote terminal output**. Anything a remote
host can send through a PTY reaches the parser. In scope:

- memory-safety and bounds failures in the parser or buffer model
  (index/argument errors, overflow, unbounded allocation);
- denial of service driven by escape sequences: amplification through count
  parameters, oversized OSC/DCS payloads, pathological reflow or scrollback
  growth, CPU-bound parser states;
- state corruption that makes a later, legitimate sequence unsafe;
- terminal-security issues relevant to hosts: unsafe OSC 52 clipboard write,
  window-manipulation or device-report responses that a host could mistake for
  user input;
- supply-chain issues in the shipped dependencies (`NStack.Core`, `Avalonia`,
  `Avalonia.Skia`).

## Out of scope

- Host application responsibilities: the library performs no network, file or
  UI I/O. If you feed untrusted bytes into a host without the documented
  clipboard/response gates, that is a host issue, not an engine vulnerability.
- Rendering differences or missing escape sequences without a security impact —
  report those as regular issues.
- Bugs that require the caller to pass already-corrupted state, or that only
  occur when `TerminalOptions.EnableLogging` is enabled on untrusted input.
- Findings from unmaintained versions, or from packages rebuilt by third
  parties.

## Security-relevant defaults

These defaults exist to protect hosts and are documented so they are not
changed silently:

- `TerminalOptions.AllowOsc52Write` is `false`: a remote host cannot overwrite
  the local clipboard through OSC 52 unless the host opts in.
- `TerminalOptions.AllowOsc52Read` is `true`: OSC 52 read queries are answered
  with the (host-supplied) clipboard contents; hosts that consider clipboard
  exfiltration a risk should disable it.
- `TerminalOptions.EnableLogging` is `false`: parser diagnostics never write to
  the console unless explicitly enabled, because a hostile stream can make
  logging itself the bottleneck.
- `TerminalOptions.LinkHandling` is `true`: OSC 8 hyperlinks are surfaced to the
  host, which decides whether to make them clickable.

## Handling of fuzzing results

The parser is continuously fuzzed (see `tools/`). Crashes and hangs found by
fuzzing are fixed together with a committed regression test and, where
practical, the minimized input added to the corpus fixtures. Reports that
reproduce a fuzz finding are welcome even if the finding is already known —
include the input so it can be added to the corpus.
