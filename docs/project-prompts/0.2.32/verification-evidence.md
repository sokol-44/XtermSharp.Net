# 0.2.32 Verification evidence

Date: 2026-12-24
Branch: main

## Commands

| Command | Result | Evidence |
|---|---|---|
| `pwsh -NoProfile -File tools/dev.ps1 check` | PASS (lint=0 build=0 format=0 analyze=0 test=0) | `tools/.analysis/check/20261224-145348-check/check.log` |
| `pwsh -NoProfile -File tools/dev.ps1 audit` | PASS (core/avalonia vuln exit=0; gitleaks/osv SKIP not installed) | `tools/.analysis/audit/20261224-144235-audit/audit.log` |
| `pwsh -NoProfile -File tools/dev.ps1 check-security -List` | PASS (command wired; maps to audit) | console output (2026-12-24) |
| `dotnet test ... --filter FullyQualifiedName~OscHyperlinkTests` | PASS (9/9 net8.0, 9/9 net10.0) | console output during T2 |

## Notes

- First full `check` run failed on format (CRLF line endings in new T2 C# files). Files normalized; format PASS; full check rerun PASS.
- gitleaks: SKIP (not installed). osv-scanner: SKIP (not installed). Optional tools are reported as SKIP by audit/check-security.
- No Linux rig run in this session (no rig task required by this version scope).
- No secrets/dumps/terminal payloads added to docs/tests/artifacts.
