# Static analysis debt register (XtermSharp.Net)

Tracks deferred analyzer/style/security rule decisions for `XtermSharp.Net` (project `docs/projects/20261213-1208-static-analysis-and-code-quality-automation/`, version 0.2.12).

| Rule ID | Repo | Scope | Current Severity | Reason Deferred | Exit/Promotion Trigger | Owner/Review Date |
|---|---|---|---|---|---|---|
| category-roslynator (most rules) | XtermSharp.Net | src/XtermSharp.Net/** (ported engine) | none | Ported engine has high legacy-noise volume; mass refactor risky/out of scope | Promote selected bug rules after targeted cleanup/review | 2026-12-20 |
| category-roslynator (global default) | XtermSharp.Net | *.cs | suggestion | Phased rollout (D1-A); avoid noisy breakage while gates are established | Promote high-value rules to warning after baseline stabilizes | 2026-12-20 |
| RCS1140/1141/1142/1181 | XtermSharp.Net | global / tests | none | No mass placeholder XML docs (D9-A) | Revisit when public API docs are intentionally improved | 2026-12-20 |
| RCS1043 | XtermSharp.Net | global | none | D10-B re-evaluated; keep deferred unless real case appears | Revisit on Roslynator major bump / concrete case | 2026-12-20 |
| RCS1161 | XtermSharp.Net | global | none | D10-B deferred pending compatibility/serialization review | Revisit after enum contract review | 2026-12-20 |
| RCS1194 | XtermSharp.Net | global | none | D10-B deferred pending intentional public exception API decision | Revisit with API design change | 2026-12-20 |
| CA1001/CA1051/CA1200/CA1305/CA1510/CA1512/CA1513/CA1708/CA1711/CA1716/CA1805/CA1806/CA1822/CA1825/CA1830/CA1834/CA1845/CA1846/CA1854/CA1859/CA1861/CA1865/CA1869/CA2101/CA2201/CA2208/CA2211 | XtermSharp.Net | global (ported engine has none where noted) | suggestion/none | NetAnalyzers Recommended surfaced legacy/API-shape noise in ported code; phased rollout (D1-A/D4-A) | Promote specific rules after targeted fixes | 2026-12-20 |
| MA0001-MA0260 | XtermSharp.Net | global | suggestion | Meziantou.Analyzer added in phased mode (D8-A); bulk suppression to avoid noise | Promote selected bug/security/perf rules after review | 2026-12-20 |
| VSTHRD111 | XtermSharp.Net | global | suggestion | Can be noisy in Avalonia/UI contexts (D7-A) | Promote to warning in non-UI/library scope after review | 2026-12-20 |
| gitleaks/OSV-Scanner wrappers | XtermSharp.Net | tools/dev.ps1 | optional/skip when missing | Local optional tools (D15/D16) | Install locally or add CI in future project | 2026-12-20 |
| ArchUnitNET boundaries | XtermSharp.Net | tests | deferred (not added in 0.2.12) | Package/test wiring deferred to keep 0.2.12 low-risk; boundary rule documented | Add in next quality-gate follow-up | 2026-12-20 |