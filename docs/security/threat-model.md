# XtermSharp.Net Security Threat Model (0.2.32 baseline)

## Scope

XtermSharp.Net is a terminal emulator library (`XtermSharp.Net`) plus Avalonia control (`XtermSharp.Net.Avalonia`). It parses terminal escape sequences and maintains terminal state; host applications embed it and own OS side effects (clipboard, URI launch, process/network I/O).

This model covers the library surface as of 0.2.32 hardening pass. It is a baseline, not a claim of complete security.

## Assets

- Terminal buffer/content and cursor state (may contain sensitive remote output).
- Clipboard data exposed via OSC 52 query/write events.
- Hyperlink/title metadata emitted or stored by parser.
- Host terminal responses sent back through delegate (`SendResponse`).
- Package/dependency supply chain.

## Trust boundaries

- **TB1 Remote terminal data -> parser/engine**: bytes/strings fed by host (often from remote SSH/session) are untrusted.
- **TB2 Engine -> host callbacks/events**: OSC 52 clipboard events, hyperlink/title state, responses are handed to host; host decides side effects.
- **TB3 Diagnostics/logging**: opt-in `EnableLogging` writes diagnostics to Console.
- **TB4 Build/dependency boundary**: NuGet packages/tooling.

## Entry points

- `Terminal.Feed(...)` / escape parser CSI/OSC/DCS/ESC handlers.
- OSC 52 clipboard (`AllowOsc52Write`, `AllowOsc52Read`).
- OSC 8 hyperlink data.
- Title/icon/answerback/other response-generating controls.
- `tools/dev.ps1` audit/check-security (developer machine).

## STRIDE summary

| Boundary | Threat | Example | Control / status | Residual / action |
|---|---|---|---|---|
| TB1 | Spoofing | Malformed control sequences impersonate expected protocol structures | Parser state machine + explicit handlers | Malformed/unknown sequences still possible; keep parser bounds/fuzz coverage as follow-up. |
| TB1 | Tampering | Crafted CSI/OSC payload mutates unexpected state | Bounded parsing, count caps, strict OSC 52 base64/UTF-8/size checks | Continue bounds tests/fuzz for new handlers. |
| TB1 | Repudiation | Hard to attribute bad remote output | Not a security-audit log; host owns session logs | Out of library scope. |
| TB1 | Information disclosure | OSC 52 query exfiltrates clipboard to remote when enabled; diagnostics echo hostile payloads | OSC 52 write denied by default; read gate exists (`AllowOsc52Read` default true, configurable); logging opt-in and unknown-OSC diagnostics log id/length only (0.2.32) | Read default remains enabled for compatibility - host must disable where clipboard query is sensitive. |
| TB1 | Denial of service | Large/crafted payloads consume CPU/memory/parser time | OSC 52 payload caps, OSC pair caps, hyperlink length cap, parser bounds in existing handlers | Fuzz/regression coverage still limited; no global payload budget for all OSCs. |
| TB1 | Elevation of privilege | N/A directly; library is in-process | No process launch/file I/O/network in library | Host-side misuse (launching unsafe URI from hyperlink) is outside library. |
| TB2 | Spoofing | Host treats untrusted hyperlink as safe/trusted | OSC 8 hyperlinks validated to absolute `http`/`https` only (0.2.32) | Host must still treat link text/target as untrusted UI input. |
| TB2 | Tampering | Unsafe URI schemes (`javascript:`, `data:`, `file:`) passed through | Scheme/shape validation rejects unsafe hyperlinks (0.2.32) | Non-http(s) safe schemes (e.g. `mailto:`) are not accepted by default. |
| TB2 | Information disclosure | Clipboard write/query side effects | Events only; host owns clipboard access; OSC 52 read can be disabled | Host policy controls actual clipboard behavior. |
| TB2 | Denial of service | Excessive event/data volume | Existing caps; no new event amplification | Host should rate-limit if needed. |
| TB3 | Information disclosure | Diagnostic logs expose terminal payloads/secrets | `EnableLogging` default off; no env-var dump banned API; unknown OSC logs id/length only (0.2.32) | Console output is process-local but may be captured by host/CI; do not enable in sensitive environments. |
| TB4 | Tampering | Vulnerable/malicious dependency | `NuGetAudit` enabled (all/moderate), analyzers/banned APIs, audit/check-security command | Optional gitleaks/OSV may be absent (SKIP); lockfile not adopted in this pass. |

## Abuse cases

- Remote attacker emits OSC 52 `?` to read clipboard when host enables read/default unchanged.
- Remote attacker emits OSC 52 payload to overwrite clipboard (blocked by default write gate).
- Remote attacker emits OSC 8 `javascript:`/`file:`/`data:` hyperlink hoping host opens it (rejected by 0.2.32 validation).
- Remote attacker floods parser with malformed OSC/CSI sequences to degrade performance (partially mitigated by caps).
- Developer enables diagnostic logging in sensitive session and captures hostile payloads in console logs (reduced by id/length-only unknown OSC logging).

## Assumptions

- Host application is trusted to wire events safely (clipboard/URI launch decisions belong to host).
- Terminal input may be fully attacker-controlled (remote server output / malicious binary stream).
- Build machine may lack optional scanners; absence is reported as SKIP, not PASS.

## Out of scope / residual risks

- Host clipboard/URI launch behavior after receiving events/data.
- Guaranteed memory erasure of terminal buffers/strings/clipboard data in managed runtime.
- Side-channel/terminal fingerprinting by remote peers.
- Full parser fuzzing corpus and long-running CI fuzz (not added in this pass).
- OSV NuGet coverage limitation when no supported lockfile exists.
