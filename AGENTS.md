# XtermSharp.Net

Terminal emulator library for .NET (VT/xterm). Shipped packages: `XtermSharp.Net` (core) and `XtermSharp.Net.Avalonia` (Avalonia control).

## Rules
- If anything is doubtful or contradictory, stop and ask - do not guess or hallucinate.
- Keep changes consistent with existing project structure and conventions.

## Dev docs
- `docs/development/quality-guardrails.md` — quality-report/quality-gate guardrails.
- `docs/development/security-guardrails.md` — dev-time bad-security-choice guardrails (DevSkim/semgrep/opengrep primary; audit/gitleaks/osv secondary).

## Commit / tag discipline (when executing version tasks)
- Commits: follow [`docs/development/git-workflow.md`](docs/development/git-workflow.md) - template `Milestone [version] - T[X] [short comment]`, one commit per `Tx` step in `todo.md` (`[version]` = version under development, `[X]` = task number, `[short comment]` = generated from a short description of the actual changes, not from `docs/project-prompts` text). Commit immediately when each `Tx` finishes; defer/batch only on an explicit user directive.
- ALWAYS create the release tag at the end of a version's work: once the last `Tx` is committed and final verification is green, tag that last task commit with a lightweight `v<Version>` tag. Tagging is part of completing the version - never leave a finished version untagged without an explicit user directive.

