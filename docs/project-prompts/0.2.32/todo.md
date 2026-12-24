# 0.2.32 - Security hardening TODO

## Source / scope

- Source project: `docs/projects/20261223-2109-security-hardening/`.
- **This project item is the only scope of this version. No unrelated fixes/features.**

## Checklist

- [x] **T1** Threat model and checklist
  - [x] Add `docs/security/threat-model.md` (trust boundaries, STRIDE, abuse cases, residual risks).
  - [x] Walk security checklist; record findings/fix-defer decisions in version folder.
  - [x] Confirm no secrets/dumps/terminal payloads in docs.
  - Note: threat model + checklist findings recorded (F-001..F-011). No secrets/payloads included.

- [x] **T2** OSC 8 hyperlink hardening
  - [x] Validate OSC 8 URI scheme/shape before storing (`http`/`https` only; reject malformed/unsafe/oversized).
  - [x] Add tests for allowed/blocked hyperlink values.
  - Note: IsAllowedHyperlinkUri allows only absolute http/https; tests cover allow/reject/clear/malformed.

- [x] **T3** Logging and hygiene
  - [x] Harden unknown-OSC diagnostic logging to avoid raw hostile payload dump (log id/length only).
  - [x] Add `SecureString` ban (and keep existing narrow bans) in `BannedSymbols.txt` with justification.
  - [x] Add key-material ignore patterns to `.gitignore`.
  - Note: unknown OSC diagnostics log payload length only; BannedSymbols + .gitignore updated.

- [x] **T4** Security gate wiring
  - [x] Add `check-security` command in `tools/dev.ps1` (runs audit; gitleaks/OSV optional/skip when absent) and document usage.
  - [x] Confirm `audit` behavior remains intact.
  - Note: check-security aliases audit; -List verified.

- [x] **T5** Verification and release
  - [x] Run `pwsh -NoProfile -File tools/dev.ps1 check` PASS.
  - [x] Run `pwsh -NoProfile -File tools/dev.ps1 audit` / `check-security` and record results (or SKIPs).
  - [x] Run `dotnet test XtermSharp.Net.slnx -c Debug` PASS (covered by check) / record evidence.
  - [x] Update `CHANGELOG.md` and any needed docs.
  - [x] Tag `v0.2.32` on the last task commit after green verification.
  - Evidence: `docs/project-prompts/0.2.32/verification-evidence.md`.

## Notes

- Do not flip `AllowOsc52Read` default silently; record decision.
- Do not claim impossible managed-runtime guarantees.





