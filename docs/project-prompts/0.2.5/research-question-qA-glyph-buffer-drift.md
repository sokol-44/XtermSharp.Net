# Research question (qA) - Glyph buffer drift / terminal text correctness

Source: `../../../../docs/work-items/20261213-1206-linux-test-parity-and-cross-platform-reliability/research/questions-index.md` (section A).
Full work-item answer: `../../../../docs/work-items/20261213-1215-glyph-rendering-comparison-harness/research/qA-answer.md`.

## Context

- Project: C#sshClient.net / XtermSharp.Net (.NET 10, Avalonia 12). Linux rig: `pwshdotnet@192.168.0.12`, Debian, pwsh 7.7.0, .NET SDK 10.0.404.
- Failure (deferred): `GlyphRenderTests.SampleText_CapturesPngWithGlyphPixels` on Linux produced `... PREEMPn` instead of expected full Debian banner text; buffer-side divergence suspected.
- Cross-platform publish targets exist (win-x64, linux-x64, linux-arm64, osx-x64, osx-arm64); macOS build-verified only.

## Questions

1. What could cause a terminal buffer text mismatch on Linux but not Windows in a Skia/Avalonia/.NET terminal app (font fallback, grapheme width, locale/encoding, line ending, PTY output differences, timing)?
2. How should a glyph-render regression test be made deterministic across Linux/Windows (font bundling, fixed font metrics, seeded text, avoid host-dependent banner text)?
3. What byte/hex-level diagnostics should be captured when a terminal buffer differs (cell dump, codepoints, widths, scrollback state, cursor position)?
4. How can Avalonia headless + Skia text rendering differences be isolated from terminal-engine parsing differences?
5. What is the best practice for golden/snapshot tests in Avalonia/Skia across OS/font stacks (tolerance, per-OS baselines, font pinning)?

## Desired answer

- Root-cause hypotheses and debug plan for glyph buffer drift.
- Deterministic test-harness design for XtermSharp.Net / Avalonia headless glyph tests.
- Diagnostics to emit on mismatch.
- Cross-platform hardening checklist and OS-matrix implications for this failure class.
