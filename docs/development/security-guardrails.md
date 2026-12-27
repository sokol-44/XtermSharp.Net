# Security guardrails (dev-time)

Local/CI-friendly guardrails for detecting bad security choices during development.

## Command

- `pwsh -NoProfile -File tools/dev.ps1 check-security` (alias: `audit`) - runs security guardrails. Artifacts under `tools/.analysis/audit/<stamp>-audit/`.

## Primary (bad security choices during development)

- **DevSkim** - insecure pattern detection in `src/`. Manual-review/noise rules `DS176209,DS172412` are ignored for this repo; font metadata files (`XtermSharp.Net.Fonts.Universal/font-manifest.json`, `FontsInfo.cs`) are excluded from DS173237 false positives. Reviewed false positives are suppressed inline with `DevSkim: ignore DSxxxx - reason`.
- **Semgrep** - SAST rules (`p/csharp` by default; override via `SEMGREP_CONFIG`).
- **Opengrep** - semgrep-compatible SAST (`--config auto --taint-intrafile`).

Primary tools fail the command on actionable findings. Semgrep/opengrep WARN (do not fail) only when no report is produced (config/network unavailable).

## Secondary (leak / vulnerable packages)

- **dotnet list package --vulnerable --include-transitive** for Core/Avalonia projects.
- **gitleaks** (`gitleaks dir . --redact ...`) - secret leak scan; uses `.gitleaks.toml` when present.
- **OSV-Scanner** source scan.

## Notes

- Do not commit secrets. Never commit gitleaks baselines with raw secret values.
- Prefer fixing findings over suppressions; suppressions must include a specific reason.
