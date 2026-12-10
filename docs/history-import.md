# History import and attribution

This repository was created by splicing two histories into one linear history:

1. upstream [`migueldeicaza/XtermSharp`](https://github.com/migueldeicaza/XtermSharp)
   (MIT), pinned at the exact revision the parent application vendored;
2. the later `CsSshClient.net` commits that touched the vendored engine.

Nothing was squashed: every upstream commit and every parent commit that touched
those paths is reachable, with original author/committer identities, so
`git log --follow` and `git blame` cross the import boundary. No upstream fix,
change or PR is sent back — the import is one-way by design.

## Pinned upstream revision

```text
1bed529cd20748ef9da43753e8dd553f65fc5582   (2020-12-04, upstream master)
```

Provenance was established by hashing every vendored file against the upstream
object database (`134` commits scanned, including `refs/pull/*/head`):

| Class | Count | Files |
| --- | --- | --- |
| byte-identical to `1bed529` | 29 | all other engine sources |
| line endings only | 4 | `Buffer.cs`, `ReflowNarrower.cs`, `ReflowStrategy.cs`, `ReflowWider.cs` |
| edited during vendoring | 3 | `InputHandlers/InputHandler.cs`, `SelectionService.cs`, `Terminal.cs` |
| not from the engine directory | 1 | `LICENSE` (MIT text copied from the upstream repo root) |

No upstream commit, branch, tag or PR head matches all 37 vendored files, and
the 7 divergent blobs exist nowhere in the upstream object database — the
divergence is local, not mixed vendoring.

Vendor import shape: upstream `XtermSharp/` (39 files at the pin) was imported
without `GlobalSuppressions.cs`, `Pty.cs` and `XtermSharp.csproj`, and the MIT
`LICENSE` was added inside the engine directory.

### Import-time edits

These are the only behavioural deltas that arrived with the vendored drop:

- `InputHandlers/InputHandler.cs`, `SelectionService.cs`: `using Rune = System.Rune;`
  (the parent's `ImplicitUsings` made the bare `Rune` ambiguous).
- `Terminal.cs`: `BellEvent` plus `Bell()` (upstream swallowed BEL), and
  `CursorStyle` / `CursorStyleChanged` / `SetCursorStyle` (upstream ignored
  DECSCUSR).
- The three edited files lost their UTF-8 BOM.

All fixes made later in the parent application (parser hardening, colour OSC,
selection/reflow guards, DECALN, DECSTR) are preserved as commits and are listed
in [CHANGELOG.md](../CHANGELOG.md) and [NOTICE](../NOTICE).

## Splice recipe (`git-filter-repo` 2.47.0)

`git-filter-repo` is used as a Python module (`python -m git_filter_repo`).

1. **Upstream pass** — fresh clone checked out at `1bed529`, tags/remotes/`refs/replace`
   removed, then:

   ```bash
   python -m git_filter_repo --refs refs/heads/main \
     --path XtermSharp/ --path-rename XtermSharp/:src/XtermSharp.Net/ --force
   ```

2. **Local pass** — `git clone --no-local` of the parent at `HEAD`, keep both
   historical engine paths and map each onto `src/XtermSharp.Net/`:

   ```bash
   python -m git_filter_repo --refs refs/heads/main \
     --path src/LightSshClient.Terminal/XtermEngine/ \
     --path src/CsSshClient.Terminal/XtermEngine/ \
     --path-rename src/LightSshClient.Terminal/XtermEngine/:src/XtermSharp.Net/ \
     --path-rename src/CsSshClient.Terminal/XtermEngine/:src/XtermSharp.Net/ --force
   ```

   (Two independent rename rules; no chaining, because neither destination is
   also a source.)

3. **CRLF probe** — `git diff` between the upstream tip and the local root gave
   11 raw vs 7 end-of-line-only differences. The delta is upstream CRLF that the
   vendor import re-saved as LF, so the local blob callback was left as a no-op
   and upstream blobs stay byte-identical (hash-verifiable against GitHub).

4. **Graft and bake** — the filtered local history was fetched as
   `local-filtered`, grafted with `git replace --graft <local-root> <upstream-tip>`,
   reset, and the replacement baked permanently with:

   ```bash
   python -m git_filter_repo --refs refs/heads/main --replace-refs delete-no-add --force
   ```

5. **Branch** — `main`.

## Verification (recorded at splice time)

```text
Filtered upstream tip : 8a0b851f069d9b5c758a420a32be21c8626e2dfc  (123 commits)
Filtered local root   : 10e0579d02b37e71536f123754216ba44daf011c
Filtered local tip    : 6f8dab4e8deebca81be10bedb3e6d1d77d2786c2  ( 29 commits)

[PASS] zero refs/replace/* references remain
[PASS] HEAD baked into commit objects (git --no-replace-objects rev-parse HEAD matches)
[PASS] lineage: 123 upstream + 29 local = 152 commits (14 merges)
[PASS] identity audit: only Miguel de Icaza and the maintainer appear
[PASS] git log --follow on src/XtermSharp.Net/Terminal.cs: 61 commits (46 upstream)
[PASS] git blame succeeds across the boundary
```

Lineage is reproducible from this repository:

```bash
git fsck --full
git for-each-ref refs/replace/                 # must print nothing
git log --follow --oneline -- src/XtermSharp.Net/Terminal.cs | tail -n 5
git blame -L 1,4 --date=short src/XtermSharp.Net/Terminal.cs
```

The current tip of `git log --follow` for `Terminal.cs` contains the post-splice
commits (`Milestone 0.2.0 - T5 …` and later), and the tail reaches upstream
commits such as `0b36789 Finish InputHandler.cs` and `8a9ca54 More`.
`git blame` mixes both: line 1 (`#nullable disable` marker) from the post-splice
`T5` commit, line 3 from upstream `8a9ca54` (2019-02-20).

## Upstream tests were not imported

Upstream ships a `netcoreapp2.1` + xUnit 2.4 test project (`8` `EscTests/*` files
plus `3` helpers) targeting its old public `Terminal` surface. Importing it would
add a dead target framework and a second test stack, so it was dropped. Its
coverage is reproduced and exceeded by:

- `tests/XtermSharp.Net.Tests/` — 76 xterm.js escape-sequence fixtures
  (`Fixtures/XtermEscapeSequences/`, byte-exact copies) plus the committed
  minimised fuzz corpus (`Fixtures/FuzzCorpus/`);
- `tests/XtermSharp.Net.Avalonia.Tests/` — headless Skia render/colour/selection
  tests and the keymapper table;
- `tools/XtermSharp.Net.Fuzz/` — the terminal libFuzzer harness with the VT
  dictionary, used for crash hunting outside CI.

## Licensing

`LICENSE` (MIT, Copyright © 2019 Miguel de Icaza) is unchanged. `NOTICE` records
the upstream project, the imported SHA, the local modifications, the bundled font
licenses, and the xterm.js lineage (`migueldeicaza/XtermSharp` is a C# port of
[`xtermjs/xterm.js`](https://github.com/xtermjs/xterm.js), MIT).
