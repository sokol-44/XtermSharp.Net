# 0.2.32 - Implementation questions / choices

## Source / scope

- Source project: `docs/projects/20261223-2109-security-hardening/`.
- **This project item is the only scope of this version. No unrelated fixes/features.**

## Decisions (locked for 0.2.32)

| ID | Question | Decision | Rationale |
|---|---|---|---|
| Q1 | OSC 52 read default (`AllowOsc52Read=true`) | **Keep default, do not flip silently**; record as threat-model risk/decision | Behavior compatibility; host can disable. Flipping is product/UX behavior change. |
| Q2 | OSC 8 hyperlink URI policy | **Allow only absolute `http`/`https` URIs**; clear/reject others | Library is non-launching but stores hyperlink data for hosts; block obvious unsafe schemes (`javascript:`, `data:`, `file:`, malformed). |
| Q3 | Logging hardening | **Keep opt-in logging default off; remove raw hostile OSC payload from unknown-OSC diagnostics** (log id/length only) | Reduces accidental sensitive/hostile payload echo when diagnostics enabled. |
| Q4 | Supply-chain gate | **Add `check-security` command** (alias/wrapper over audit incl. optional gitleaks/OSV skip) + record evidence | Workspace consistency; XtermSharp already has audit/optional scanners. |
| Q5 | Lockfile adoption | **Defer** (no `RestorePackagesWithLockFile` change in this pass) | No measured CI/RID churn evidence in this repo pass; NuGetAudit still active. |
| Q6 | Scanner policy | **Optional local tools; SKIP when absent, record** | Matches existing tooling and machine state. |
| Q7 | Banned APIs | **Add `SecureString` ban** (justified) | Narrow, low-risk hygiene; no existing use. |

## Evidence gaps / notes

- gitleaks/osv may be absent locally; record SKIP.
- OSV .NET lockfile limitation applies when no supported lockfile exists.
- Host applications control clipboard/URI side effects; library only emits events/stores parsed data.
