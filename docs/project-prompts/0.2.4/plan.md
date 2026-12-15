# 0.2.4 - Terminal diagnostics (ring, counters, snapshot export)

## Overview
Add minimal, library-safe diagnostics/observability to XtermSharp.Net, aligned with the CsSshClient.net 0.2.6 diagnostics direction but scoped to library concerns (no app/process/watchdog/config/retention).

Source of truth / direction:
- `docs/work-items/20261213-1204-diagnostics-crashdump-observability/` (CsSshClient-scoped work item; used as direction/wisdom)
- CsSshClient.net 0.2.6 implementation (`DebugLog`/snapshot pattern) as reference
- User decision (2026-12-14): target XtermSharp.Net **0.2.4**; scope **S1 + S3 + small S2 snapshot**; skip S5-S9; file export **yes** (caller-supplied path, no app config/retention).

## Scope
- In scope:
  - S1: bounded in-memory diagnostics ring/logger (`TerminalDiagnostics`) with sanitized messages and bounded tail.
  - S3: minimal counters/hooks for resize, reflow, erase-in-display, erase-in-line, scroll (no behavior change).
  - S2 (small): safe diagnostic snapshot (metadata + counters + bounded tail) and caller-path file export.
  - Public API additions required for the above (minimal; `PublicAPI.Unshipped.txt`).
  - Tests for diagnostics/snapshot and bridge/control-level search/zoom wiring (Q2b=A).
- Out of scope (S5-S9 / app concerns): process watchdog/IPC/exit codes, AppDomain/Process crash hooks, SSH session registry, app config loader, log/dump dirs/retention, full diagnostic bundle zip, native dumps.

## Architecture / risk notes
- Keep diagnostics BCL-only and best-effort; no I/O except explicit caller-requested snapshot file write.
- Do not log terminal content/secrets; snapshot/ring contains metadata and sanitized messages only.
- Instrumentation must be minimal and must not change terminal behavior.
- Only existing tests changed when needed to support ported/added tests (none required).

## Task List

### Phase 1: API + implementation
- [x] Task 1: Add `TerminalDiagnostics` (bounded ring + counters + record/tail).
- [x] Task 2: Add `TerminalDiagnosticSnapshot` (safe metadata + bounded tail).
- [x] Task 3: Expose `Terminal.Diagnostics`, `GetDiagnosticSnapshot(...)`, `WriteDiagnosticSnapshot(path, ...)`.
- [x] Task 4: Instrument resize/reflow/erase/scroll counters and minimal resize/reflow records.

### Phase 2: Tests
- [x] Task 5 (Q2b=A): Add XtermSharp.Net.Avalonia search/zoom tests at bridge/control level (no fake app VM).
- [x] Task 6: Add XtermSharp.Net diagnostics tests (ring bound, counters/snapshot, file write).

### Phase 3: Verification/release
- [x] Task 7: Build solution and run XtermSharp.Net + XtermSharp.Net.Avalonia tests.
- [x] Task 8: Commit/tag/push `v0.2.4`.

## Verification (from `XtermSharp.Net/`)
- `dotnet build XtermSharp.Net.slnx -c Debug`
- `dotnet test tests/XtermSharp.Net.Tests/XtermSharp.Net.Tests.csproj -c Debug`
- `dotnet test tests/XtermSharp.Net.Avalonia.Tests/XtermSharp.Net.Avalonia.Tests.csproj -c Debug`

## Outcome
- Implemented in `a78b8dd` (`feat: add terminal diagnostics ring, counters, and snapshot export`).
- Tagged/pushed `v0.2.4`.
- Verification (2026-12-14, local): build clean; `XtermSharp.Net.Tests` passed; `XtermSharp.Net.Avalonia.Tests` passed (101 passed, 1 skipped).
- Follow-up docs badge commit: `57bc53c`.
