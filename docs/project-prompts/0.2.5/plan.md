# 0.2.5 - Linux glyph/reflow determinism & test hardening

## Overview

Harden XtermSharp.Net terminal correctness and tests for cross-platform determinism, focused on the Linux glyph/buffer drift reported by CsSshClient.net (`GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` produced `... PREEMPn` on Debian rig; test deferred). This version targets the XtermSharp.Net-side root causes/invariants (buffer/reflow/resize/render) and deterministic test patterns.

Source of truth / research:
- `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (main; qA answer primary, qD/qE supporting)
- `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/` (glyph diagnostic/comparison tooling: cell/hex dumps, deterministic capture, font pinning, comparators)
- CsSshClient.net companion: `../../../../CsSshClient.net/docs/project-prompts/0.2.7/` (Desktop harness/rig evidence/skip governance)
- Existing XtermSharp.Net visual/reflow context: `../0.2.2/`, `../0.2.3/`, `../0.2.4/`

## Scope

- Only scope of this version: work item 1206 (glyph track moved to 1215) as implemented in XtermSharp.Net 0.2.5. No unrelated fixes/features.
- In scope:
  - Reproduce/isolate Linux glyph buffer-text drift (`... PREEMPn`) at engine/control boundary (buffer/reflow/resize race vs render).
  - Fix XtermSharp.Net engine/control behavior if a real invariant is broken (resize clamp/right-margin overwrite, wrapped-line copy/reflow edge, drain/arrange race exposure).
  - Add deterministic tests: seeded UTF-8 fixtures (no host banner), pinned cols/rows/font assumptions, buffer assertions before pixel assertions.
  - Add diagnostics/helpers for cell/hex dumps in tests when mismatch occurs (codepoint/width/attr/cursor/cols/rows).
  - Document font/render test guidance (bundled SIL OFL font, no exact cross-OS PNG hash; structural ink/luminance thresholds).
- Out of scope:
  - New terminal protocol/features unrelated to drift/reflow/render correctness.
  - SSH/client app logic (lives in CsSshClient.net).
  - CI infrastructure changes outside repo scripts/docs.

## Architecture / risk notes

- Treat buffer state as source of truth: engine buffer assertions must pass before Skia/Avalonia pixel assertions.
- Do not depend on host-installed fonts or host MOTD/`uname` output in deterministic tests.
- Cross-OS rendering differs (DirectWrite vs FreeType); avoid raw PNG SHA-256 equality across OS.
- Keep parser/reflow fixes minimal and regression-covered; avoid behavior changes outside the failing invariant.
- If fix belongs in CsSshClient Desktop test harness only, record that explicitly and keep this version docs-only/minimal.

## Task List

### Phase 1: Reproduce / isolate (qA)

- [ ] Capture/confirm reproduction details for `... PREEMPn` (Linux rig, cols/rows/font/cell metrics, input bytes, buffer dump).
- [ ] Determine whether mismatch is engine buffer state, reflow/resize clamp, or render-only (Skia/font fallback) artifact.
- [ ] Add/extend a failing deterministic regression test (engine-level first where possible).

### Phase 2: Fix invariants

- [ ] Fix confirmed engine/control issue (candidate areas: `ReflowWider`/`ReflowNarrower`, resize clamp, right-margin overwrite/DECAWM interaction, arrange-vs-feed race handling contract).
- [ ] Ensure `CharData.Null` / wide-char spacer (`Width==0`) / BCE background invariants remain intact (no regressions from 0.2.2).
- [ ] Keep diagnostics/snapshot API behavior stable (0.2.4) unless minimal extension needed for tests.

### Phase 3: Deterministic test hardening

- [ ] Add bundled SIL OFL monospace test font (`avares://`) for Avalonia glyph tests that need rendering.
- [ ] Replace/avoid host-banner fixtures with seeded UTF-8 byte fixtures.
- [ ] Add buffer/cell hex dump helper for assertion failures.
- [ ] Use frame pump (`Dispatcher.UIThread.RunJobs()` + `AvaloniaHeadlessPlatform.ForceRenderTimerTick()`) before capture.
- [ ] Use structural ink-pixel/luminance threshold checks; no exact cross-OS PNG hash.

### Phase 4: Verification / handoff

- [ ] `dotnet build XtermSharp.Net.slnx -c Debug` clean.
- [ ] `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug` passes.
- [ ] `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug` passes (Windows).
- [ ] Linux rig validation for touched glyph/reflow tests (record evidence in CsSshClient 0.2.7 / work item as appropriate).
- [ ] Coordinate CsSshClient.net dependency bump / test unskip.

## Verification (from `XtermSharp.Net/`)

- `dotnet build XtermSharp.Net.slnx -c Debug`
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`
- `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug`

## Outcome

- Pending implementation.
