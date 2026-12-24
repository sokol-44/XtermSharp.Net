# 0.2.32 - Security hardening (plan)

## Source work item

- Workspace project: `docs/projects/20261223-2109-security-hardening/`.
- **This project item is the only scope of this version. No unrelated fixes/features.**

## Overview

Threat-model-first hardening pass for XtermSharp.Net (terminal emulator library). The main untrusted input is remote-controlled terminal escape-sequence data (CSI/OSC/DCS), including OSC 52 clipboard and OSC 8 hyperlinks. The library does not perform file I/O or launch URIs, but it parses hostile input and exposes clipboard/hyperlink/title data to hosts.

## Scope

In scope:
- `docs/security/threat-model.md` + checklist findings.
- Targeted controls in OSC 8 hyperlink handling and diagnostic logging.
- BannedSymbols/.gitignore/analyzer hygiene.
- `check-security` dev command (audit + optional gitleaks/OSV, skip when absent).
- Verification evidence and changelog/docs.

Out of scope:
- Feature work, parser redesign, default-behavior flip for OSC52 read, dependency upgrades without advisory.

## Architecture / current behavior (verified baseline)

- OSC 52: `AllowOsc52Write` default false, `AllowOsc52Read` default true; payload size/base64/strict UTF-8 caps enforced; events raised to host (`ClipboardWrite`/`ClipboardQuery`).
- OSC 8: hyperlink URI stored in `CurrentHyperlink` (trimmed to 2048 chars) with no scheme validation; no URI launch in library/Avalonia control.
- Logging: `Terminal.Report`/`Log`/`Error` are opt-in (`EnableLogging=false` default) and write to Console; unknown OSC fallback passes identifier/data args.
- No file I/O / no Process.Start / no network in src.
- Analyzers: `TreatWarningsAsErrors`, `AnalysisMode=Recommended`, `NuGetAudit=all/moderate`, BannedSymbols minimal (`GetEnvironmentVariables` only). No `SecureString` ban.
- `tools/dev.ps1` has `audit` (includes optional gitleaks/osv) but no `check-security` command name; `check` excludes audit.

## Design decisions

1. **No silent OSC52 read default flip** - keep `AllowOsc52Read=true` default (behavior compatibility) but record clipboard exfil risk as explicit threat-model finding/residual decision.
2. **OSC 8 scheme validation (defense-in-depth)** - accept only explicit safe schemes (`http`, `https`) for stored hyperlinks; reject/clear unsafe or malformed values (`javascript:`, `data:`, `file:`, empty/oversized/invalid). Library remains non-launching.
3. **Diagnostic log hardening** - keep opt-in logging default off; avoid dumping raw hostile OSC payload bytes/strings in unknown-OSC diagnostics (log id/length only).
4. **Supply-chain gate naming** - add `check-security` command wrapping existing audit behavior (NuGet vulnerable check + optional gitleaks/OSV skip-when-absent) for consistency with workspace convention; keep `audit` working.
5. **Residual risk documented** - host-side clipboard/URI handling is outside library; terminal payloads are untrusted; no guarantee about host logs/dumps.

## Phased tasks

- T1: threat model + checklist findings.
- T2: OSC 8 hyperlink validation + tests.
- T3: logging hardening + BannedSymbols/.gitignore.
- T4: check-security command/docs.
- T5: audit/triage + verification evidence + changelog/tag.

## Verification commands

- `dotnet test XtermSharp.Net.slnx -c Debug`
- `pwsh -NoProfile -File tools/dev.ps1 check`
- `pwsh -NoProfile -File tools/dev.ps1 audit`
- `pwsh -NoProfile -File tools/dev.ps1 check-security`

## Risks

- OSC 8 scheme restriction could hide links previously exposed; limited to http/https (common terminal hyperlinks) and documented.
- Logging change reduces diagnostic detail but removes hostile payload echo.
- Optional scanners may be absent locally (SKIP recorded).

## Outcome / evidence

- (filled during execution)

## Outcome / evidence

- T1: threat model (`docs/security/threat-model.md`) and checklist findings (`docs/project-prompts/0.2.32/security-checklist-findings.md`).
- T2: OSC 8 hyperlinks restricted to absolute http/https (`IsAllowedHyperlinkUri`); tests added (`OscHyperlinkTests`, 9/9 net8.0+net10.0).
- T3: unknown OSC diagnostics omit raw payload (length only); `SecureString` banned; .gitignore key-material patterns added.
- T4: `tools/dev.ps1 check-security` command added (audit alias; optional gitleaks/osv skip when absent).
- T5: `dev.ps1 check` PASS (`tools/.analysis/check/20261224-145348-check/check.log`, lint/build/format/analyze/test=0). `dev.ps1 audit` PASS (`tools/.analysis/audit/20261224-144235-audit/audit.log`, vuln exits 0, gitleaks/osv SKIP). Changelog updated. Tag `v0.2.32` on last task commit.
