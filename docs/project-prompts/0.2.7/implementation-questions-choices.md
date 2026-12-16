# 0.2.7 - Implementation questions / choices

## Source / scope

- Source work item: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/`
- Scope: XtermSharp.Net test-side glyph comparison harness only. No unrelated fixes/features.

## 1) Comparator location

Context: Existing glyph tests live in `tests/XtermSharp.Net.Avalonia.Tests/GlyphRenderTests.cs` with local `GlyphCompare`.

- [x] **A. Add small helper classes in `XtermSharp.Net.Avalonia.Tests` (same test project), refactor minimally from `GlyphRenderTests`.**
- [ ] **B. New separate test project for glyph harness.**
- [ ] **C. Put comparator in runtime library.**

Comment/Reason: Keep scope minimal and close to existing headless Avalonia/Skia test harness; no runtime behavior/API changes.

## 2) Pinned font strategy

Context: 6B uses Fixedsys Excelsior (`FSEX301.ttf`) as baseline; FSEX lacks CJK/braille/Thai/Hebrew (known). 6A may need broader fonts.

- [x] **A. Pin `FSEX301.ttf` (explicit path / copied test asset) for v3/ASCII/box/block baseline; record missing-glyph classes as expected limitations.**
- [ ] **B. Bundle multiple SIL/OFL fonts per script class now.**
- [ ] **C. Use system-installed fonts.**

Comment/Reason: Matches selected 6B baseline and existing evidence; deterministic and license-safe for repo-local file already used. Additional fonts can be added later per fixture class.

## 3) Report/artifact output

Context: 5A/5B/5C selected in work item.

- [x] **A. Emit JSON summary line + human summary in test output; write failure artifacts under gitignored `artifacts/glyph-harness/` (or test output) when mismatch.**
- [ ] **B. Stdout only, no files.**
- [ ] **C. Commit golden artifacts.**

Comment/Reason: Agent-readable + human-readable; avoid committing noisy per-OS images.

## 4) Perceptual hash (3D)

Context: 3D selected but should be secondary.

- [x] **A. Implement hash over normalized ink mask after structural gates; do not make it sole pass/fail gate.**
- [ ] **B. Skip hash entirely.**
- [ ] **C. Hash raw full-frame screenshots.**

Comment/Reason: Matches work-item choice 3D and normalization policy.

## 5) Engine/control changes

Context: 1215 may expose real bugs, but this version's stated deliverable is harness/tests.

- [x] **A. No engine/control behavior changes unless a failing invariant proves a real bug; if found, record as explicit follow-up/minimal fix with evidence.**
- [ ] **B. Fix rendering issues opportunistically while adding harness.**

Comment/Reason: Keeps scope controlled; harness first.