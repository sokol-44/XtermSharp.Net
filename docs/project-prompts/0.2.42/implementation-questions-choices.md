# 0.2.42 - Implementation questions / choices

## Source / scope

- Source work item: user request in this session (2026-12-27) to plan work in `XtermSharp.Net` similar to `CsSshClient.net` `0.2.36`, based on committed `0.2.41` (`995c140`, tag `v0.2.41`).
- **This source work item is the only scope of this version (no unrelated fixes/features).**
- Status: decisions locked (D1-A, D2-A, D3-A, D4-B, D5-A); implementation started.

## D1. Version number and versioning mechanism

- Context: `v0.2.41` is the current tag; `Directory.Build.props` is MinVer tag-driven (no `<Version>` element).
- Options:
  - A. `0.2.42` (next patch; create lightweight `v0.2.42` tag on the last task commit, no `<Version>` edit).
  - B. `0.3.0` (minor bump).
- Recommendation/impact: A matches `CsSshClient.net` `0.2.36` and prior tooling-only releases in this repo (0.2.40, 0.2.41); no product API/behavior changes.
- [X] Option A.
- [ ] Option B.

Comment/Reason: Tag-driven SemVer patch bump keeps the release consistent with dev-tooling-only scope; selecting B would require a broader scope justification.

## D2. Consolidating `tools/quality-report.ps1` and `tools/quality-gate.ps1`

- Context: both scripts live directly in `tools/` with their own `param()` blocks; `tools/dev.ps1` currently invokes them as child `pwsh -File` processes, and `tools/dev-lib/common.ps1` is an unused scaffold.
- Options:
  - A. Move both into `tools/dev-lib/` as in-process `dev.ps1` command modules; expose `-Path`, `-CcnThreshold`, `-LengthThreshold`, `-MaxCcn`, `-MaxNloc`, `-MaxDuplicateLinePercent` on `dev.ps1`; share helpers via `tools/dev-lib/common.ps1`; retire root-level scripts and update `docs/development/quality-guardrails.md`.
  - B. Keep scripts in `tools/` and retain thin child-process wrappers.
- Recommendation/impact: A mirrors `CsSshClient.net` `0.2.36` D3-A (one implementation per tool in `tools/dev-lib/`, no extra process, switches available from `dev.ps1`). Must avoid dot-sourcing scripts with their own `param()` block.
- [x] Option A.
- [ ] Option B.

Comment/Reason: Matches the intended `tools/dev.ps1` + `tools/dev-lib/` architecture and populates the existing `common.ps1` scaffold without changing tool behavior or thresholds.

## D3. Sorting tool names in `dev.ps1` help

- Context: `Show-Help` hardcodes 10 commands in historical order (`build test format analyze lint audit check-security quality-report quality-gate check`); there is no per-command help.
- Options:
  - A. Introduce one alphabetically sorted `$devCommands` catalog used by dispatch and `Show-Help`; derive the displayed catalog from it and add `<command> help` per command.
  - B. Sort only the displayed `Show-Help` text/line, leaving dispatch/catalog unsorted.
- Recommendation/impact: A gives a single sorted source of truth (as in `CsSshClient.net` `0.2.36` D4-A); a keyed `switch` makes ordering behavior-neutral and `<command> help` improves discoverability after consolidation.
- [x] Option A.
- [ ] Option B.

Comment/Reason: One canonical sorted catalog avoids drift between help and dispatch; keeping `audit`/`check-security` alias semantics intact prevents regressions.

## D4. Gate severity for `quality-report` and `quality-gate` in `dev.ps1 check`

- Context: `quality-report` is report-first and `quality-gate` already SKIPs when `lizard`/`jscpd` are absent; `Invoke-Check` currently runs only `lint,build,format,analyze,test`.
- Options:
  - A. Preserve `check` steps unchanged (quality tools remain separate commands).
  - B. Wire both into `dev.ps1 check` with soft-fail (SKIP, exit 0) when `lizard`/`jscpd` are unavailable; real budget violations still fail the gate.
- Recommendation/impact: B mirrors the user-selected `CsSshClient.net` `0.2.36` D5 ("But soft fail if tools are not available") and keeps host-independent runs green while preserving regression protection where tools exist.
- [ ] Option A.
- [x] Option B.

Comment/Reason: Soft-fail on missing optional tools avoids breaking hosts without Python/Node tooling, while existing budget thresholds (CCN 100, NLOC 450, duplicate lines 7.0%) remain enforced when tools are present.

## D5. Linux parity collector analog for this repo

- Context: `CsSshClient.net` `0.2.36` landed a hardened `tools/dev-lib/collect-linux-parity.ps1` + `linux-parity` command and `docs/development/dev-linux.md`. `XtermSharp.Net` has no Linux parity command/doc; the existing workspace collector in `CsSshClient.net` already inventories this repo's NuGet references and shared 0.2.35+ dev tooling.
- Options:
  - A. Defer: no `linux-parity` command in `XtermSharp.Net`; continue using `CsSshClient.net`'s collector for workspace Linux parity.
  - B. Add a repo-specific hardened `tools/dev-lib/collect-linux-parity.ps1` + `linux-parity` command (UTF-16LE/NUL-safe probing, namespace-aware XML, guarded JSON, credential/proxy redaction, UTF-8 no-BOM report) and `docs/development/dev-linux.md` for library-only Linux build/test setup.
- Recommendation/impact: A avoids duplicating a workspace-wide collector for a library repo with no Linux setup doc; B adds a separate task/Tx if a standalone `XtermSharp.Net` parity report is wanted.
- [x] Option A.
- [ ] Option B.

Comment/Reason: Select A to keep this version a pure consolidation of existing dev tools; select B only if a separate `XtermSharp.Net` Linux parity report is explicitly desired, in which case plan.md/todo.md must add a dedicated task.
