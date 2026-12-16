# 0.2.5 TODO - Linux glyph/reflow determinism & test hardening

Source: `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/` (qA primary).
Plan: `plan.md`. Research: `research-context.md`, `research-question-qA-glyph-buffer-drift.md`, `research-question-qA-glyph-buffer-drift-answer.md`.

> Scope: only work item 1206 (glyph track 1215) for XtermSharp.Net 0.2.5. No unrelated fixes/features.

## Decisions / blockers

- [x] qA research answer captured (work item).
- [x] Reproduced on Linux rig with cell/hex diagnostics (`... PREEMP` row 0 end, wrapped continuation `_DYNAMIC Debian`).
- [x] Confirm ownership split with CsSshClient 0.2.7 (default): engine/reflow/render invariants + deterministic engine/control tests here; CsSshClient 0.2.7 owns Desktop harness/rig evidence/skip-governance + dependency bump/unskip.

## A. Reproduce / isolate

- [x] Captured failing case details on Debian rig: `Cols=49 Rows=14 CursorX=15 CursorY=1 YBase=0`; row 0 ended `PREEMPT`, row 1 `_DYNAMIC Debian` (full 64-char sample preserved, wrapped).
- [x] Determined cause: not buffer drift/corruption; fixed 640px width resolved to 49 cols on Linux font metrics, so 64-char sample wrapped. Harness assumed row 0 fit.
- [x] Deterministic regression fixed in existing test (buffer reconstructed across wrapped rows).

## B. Fix invariants

- [x] No XtermSharp engine reflow/resize overwrite fix needed for this evidence (buffer correct).
- [x] No unrelated behavior changes.

## C. Deterministic test hardening

- [ ] (Deferred to 1215) Bundle SIL OFL monospace test font (`avares://`) for glyph-render tests (optional hardening).
- [x] Test no longer assumes full sample fits row 0 (reconstructs wrapped buffer rows).
- [x] Added buffer/cell hex dump helper for glyph assertion failures (`DumpRowHex`).
- [ ] (Deferred to 1215) Pump Avalonia dispatcher/frame ticks before frame capture.
- [x] Buffer assertion is now cols/width-independent; pixel ink threshold retained.

## D. Verification / handoff

- [x] `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug --filter SampleText_CapturesPngWithGlyphPixels` passes (Windows, net8.0+net10.0).
- [x] Linux rig validation: same test passes on Debian (`pwshdotnet@192.168.0.12`, /tmp copy with fixed test) net8.0+net10.0.
- [x] Full solution build/tests pass on Windows (`dotnet build/test XtermSharp.Net.slnx -c Debug`: 100+102+102 tests pass, 0 failures).
- [ ] Tag/release `v0.2.5` (after decision) so CsSshClient can bump dependency.
- [ ] CsSshClient.net follow-up (after tag): bump `XtermSharp.Net.Avalonia` from `[0.2.3]` to `0.2.5`; no Desktop GlyphRenderTests exists to unskip (reconcile 0.2.7 docs).
