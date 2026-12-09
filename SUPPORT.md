# Support

## Where to ask

| I want to… | Go to |
| --- | --- |
| Ask "how do I…?" or "can it…?" | [GitHub Discussions](https://github.com/sokol-44/XtermSharp.Net/discussions) |
| Report a reproducible bug | [Issues](https://github.com/sokol-44/XtermSharp.Net/issues) with the *bug* template |
| Request a feature or sequence | [Issues](https://github.com/sokol-44/XtermSharp.Net/issues) with the *feature* template |
| Report a security problem | **Privately** — see [SECURITY.md](SECURITY.md) |
| Read generated architecture docs | [deepwiki.com/sokol-44/XtermSharp.Net](https://deepwiki.com/sokol-44/XtermSharp.Net) |
| See what changed | [CHANGELOG.md](CHANGELOG.md) |

## What to include in a bug report

- Package and version (`XtermSharp.Net` and/or `XtermSharp.Net.Avalonia`), target
  framework (`net8.0` / `net10.0`), OS, and the host application if relevant.
- The exact terminal output — escape sequences included — that triggers the
  problem. A hex dump or a C# `"…"` literal with `\x1b` escapes is easiest to
  replay; screenshots alone cannot be reproduced.
- What you expected on screen and what you got (grid contents, cursor position,
  emitted response bytes).
- A minimal reproducer: a small `Terminal` + `Feed(...)` snippet, a failing test,
  or a repository link.
- Version information: the output of `dotnet --info` (first lines are enough)
  and, if the problem is rendering-related, the UI backend in use.

## Scope of support

Free, best-effort community support on the channels above. There is no
commercial support offering and no guaranteed response time outside the
security policy.

Supported:
- the latest released version of both packages;
- `net8.0` and `net10.0` on Windows, Linux and macOS;
- build and test failures caused by this repository.

Not supported:
- custom forks or locally modified copies;
- third-party terminals, SSH clients or UI frameworks — ask their maintainers;
- emulation of vendor-specific or proprietary terminal extensions that are not
  in the compatibility matrix;
- debugging a host application's threading or transport code. The engine is not
  thread-safe: callers must serialize `Feed`, `Resize` and buffer reads.

## Before filing

1. Search existing issues and discussions.
2. Check `docs/terminal-compatibility.md` — the sequence may be intentionally
   unsupported.
3. Reproduce on the latest release.
4. Reduce the report to the smallest input that still fails.

## Contributing a fix

See [CONTRIBUTING.md](CONTRIBUTING.md). Fixes for parser or buffer bugs need a
regression test; fuzz findings need the minimized input committed to the corpus.
