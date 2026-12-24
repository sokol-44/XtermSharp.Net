# 0.2.32 Security checklist findings

Source: `docs/projects/20261223-2109-security-hardening/` checklist, applied to XtermSharp.Net.
Scope: **this project item only**.

## Findings

| ID | Area | Severity | Evidence | Decision |
|---|---|---:|---|---|
| F-001 | OSC 52 clipboard read default | Medium | `src/XtermSharp.Net/TerminalOptions.cs`: `AllowOsc52Read = true` default; `OscClipboard` sends query event when enabled. | **Residual / documented.** No silent default flip (Q1). Threat model records exfil risk; host may set false. |
| F-002 | OSC 52 clipboard write | Low | `AllowOsc52Write` default false; strict caps/base64/UTF-8 validation in `TerminalColorOscExtensions.OscClipboard`. | **Keep.** Good default. |
| F-003 | OSC 8 hyperlink unsafe scheme passthrough | Medium | `src/XtermSharp.Net/InputHandlers/HyperlinkOscExtensions.cs` stored any non-empty URI string (trimmed) with no scheme validation. | **Fix now (T2).** Allow only absolute `http`/`https`; reject others. |
| F-004 | Diagnostic logging can echo hostile OSC payload | Low | `Terminal.Error("Unknown OSC code", identifier, data)` passed raw OSC payload args; logging is opt-in (`EnableLogging=false`) but dangerous when enabled. | **Fix now (T3).** Log id/length only; no raw payload. |
| F-005 | Banned APIs minimal | Low | `BannedSymbols.txt` only banned `Environment.GetEnvironmentVariables`. | **Fix now (T3).** Add `SecureString` ban. |
| F-006 | .gitignore missing key-material patterns | Low | `.gitignore` had no `*.pem/*.ppk/*.key/id_*/*.pfx` patterns. | **Fix now (T3).** Add patterns. |
| F-007 | No file/path IO in library | Info | No `File.*`/`Directory.*`/`GetFullPath` usage in `src/`. | **N/A.** Path-safety controls not applicable. |
| F-008 | No URI launch / process start in library | Info | No `Process.Start`/`LaunchUri` in src. | **N/A.** Host owns launch. |
| F-009 | Supply-chain gate naming/coverage | Low | `dev.ps1 audit` exists (NuGet vulnerable + optional gitleaks/OSV) but no `check-security` command; `check` excludes audit. | **Fix now (T4).** Add `check-security` command; keep audit/check behavior. |
| F-010 | Optional scanners may be absent | Info | gitleaks/osv not installed on this machine (expected). | **Record SKIP.** Not a pass. |
| F-011 | NuGet lockfile not adopted | Low | No `packages.lock.json`. OSV NuGet coverage limited to supported lockfiles. | **Defer (Q5).** Needs measured evidence; NuGetAudit active. |

## Summary

Fix now: F-003, F-004, F-005, F-006, F-009. Residual/decision: F-001. Deferred: F-011. N/A: F-007/F-008.
