# Git workflow

- Template: `Milestone [version] - T[X] [short comment]`.
  - `[version]` = version currently under development (e.g. `0.2.8`), matching
    the active `docs/project-prompts/<version>/` plan / target `v<version>` tag
    (versioning is MinVer tag-driven; see `Directory.Build.props`).
  - `T[X]` = the task identifier from that version's `docs/project-prompts/<version>/todo.md`
    (T1, T2, ... Tn).
  - `[short comment]` = generated from a short description of the actual changes
    (the work performed / diff). Do NOT copy or derive it from `docs/project-prompts`
    text (spec, plan, or `todo.md` wording); `docs/project-prompts/<version>/todo.md`
    is used only to obtain the `T[X]` identifier.
- One commit per `Tx` step in `todo.md`: commit each completed task individually.
  Do not batch several tasks into one commit, and do not split one task across
  several commits without an explicit user directive.
- Commit immediately when a `Tx` finishes: staging its changes and creating its
  commit is part of completing the task. Do not leave finished `Tx` work
  uncommitted and do not wait for a separate user request to commit. Only an
  explicit user directive may defer or batch the commit.
- Documentation changes required by a `Tx` (code-adjacent docs, version plan/todo/evidence updates, README/CHANGELOG updates done as part of that task) belong in that task's commit; do not split them into a separate docs-only commit. Non-task commits (docs-only prep outside any `Tx`, version tags, wrap-up) keep the same style, e.g. `docs(0.2.8): ...` or `Milestone 0.2.8 - T4 tag v0.2.8 final state`.
- ALWAYS create the release tag at the end of a version's work: once the last
  `Tx` is committed and final verification is green, tag that last task commit
  with a lightweight `v<Version>` tag (e.g. `v0.2.8`). Tagging is part of
  completing the version, not an optional wrap-up - never leave a finished
  version untagged without an explicit user directive. Trailing docs-only or
  instruction/meta commits belong after the tag; the tag marks the version's
  final task state.
