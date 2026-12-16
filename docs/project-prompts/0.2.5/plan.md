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

- [x] Captured reproduction details on Linux rig (`Cols=49 Rows=14`, row 0 ended `PREEMPT`, row 1 `_DYNAMIC Debian`; full 64-char sample preserved, wrapped).
- [x] Determined mismatch cause: not engine buffer corruption/reflow overwrite; harness assumed sample fit row 0 while Linux font metrics produced narrower columns.
- [x] Fixed deterministic regression in existing glyph test (reconstruct wrapped buffer rows before assertion).

### Phase 2: Fix invariants

- [x] No XtermSharp engine/control invariant fix required for this evidence (buffer correct).
- [x] No unrelated behavior changes.

### Phase 3: Deterministic test hardening

- [ ] (Deferred to 1215) Add bundled SIL OFL monospace test font (`avares://`) for Avalonia glyph tests that need rendering.
- [x] Test no longer assumes fixed-row fit for fixed-pixel sample (wrapped-buffer reconstruction).
- [x] Added buffer/cell hex dump helper (`DumpRowHex`) for assertion failures.
- [ ] (Deferred to 1215) Pump Avalonia dispatcher/frame ticks before capture.
- [x] Kept structural ink-pixel threshold checks; no exact cross-OS PNG hash.
- [x] Added initial glyph mask comparator (`GlyphCompare`) and geometric invariants (`Space_RendersNoInkMask`, `FullBlock_RendersDenseInk`) (1215 support).

### Phase 4: Verification / handoff

- [x] `dotnet build XtermSharp.Net.slnx -c Debug` clean (Windows).
- [x] `dotnet test XtermSharp.Net.slnx -c Debug` passes (Windows): net8.0+net10.0, 0 failures.
- [x] `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` passes on Windows (net8.0+net10.0).
- [x] Linux rig validation: same glyph test passes on Debian (`pwshdotnet@192.168.0.12`, temp copy with fixed test) net8.0+net10.0.
- [ ] Tag/release `v0.2.5` (decision accepted) to publish fix.
- [ ] CsSshClient.net follow-up after tag: bump `XtermSharp.Net.Avalonia` `[0.2.3]` -> `0.2.5`; reconcile 0.2.7 “unskip Desktop glyph test” note (no Desktop GlyphRenderTests exists).

## Verification (from `XtermSharp.Net/`)

- `dotnet build XtermSharp.Net.slnx -c Debug`
- `dotnet test XtermSharp.Net.slnx -c Debug`

## Outcome

- Session progress (2026-12-16): qA reproduced on Linux rig; root cause isolated to harness/cols assumption (not buffer corruption). `GlyphRenderTests` fixed (deterministic wrapped-row assertion + hex dump). Added `GlyphCompare` and two geometric ink invariants. Windows solution build/tests green; Linux rig targeted glyph test green.
- Decisions (2026-12-16): (1) close 0.2.5 as 1215 fix release, no engine behavior change; (2) defer font bundling/frame-pump polish to `docs/work-items/20261213-1215-glyph-rendering-comparison-harness/`; (3) tag `v0.2.5` then bump CsSshClient dependency.
