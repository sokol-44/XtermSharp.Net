# 0.2.44 implementation questions / choices

## Source

- Source work item: `docs/projects/20261229-2038-xtermsharp-winforms-direct-bridge/` (2026-12-29).
- Scope rule: **this source work item is the only scope of this version (no unrelated fixes/features).**

## Q1. Package / project name

**Context:** New WinForms frontend needs a clear package/project identity.

**Options:**
- [x] A. `XtermSharp.Net.WinForms` (`src/XtermSharp.Net.WinForms/`) — mirrors existing `XtermSharp.Net.Avalonia` naming.
- [ ] B. `XtermSharp.Net.Windows.WinForms` or other name.
- [ ] C. Fold into an existing package (not recommended).

**Recommendation:** A.
**Impact:** A keeps naming consistent and makes package boundaries obvious.
Comment/Reason: Planning default (confirm before implementation). Matches existing frontend naming and keeps Windows-only dependency isolated.

## Q2. Rendering host for MVP

**Context:** SkiaSharp provides WinForms controls. MCP research confirmed `SKControl` (software, `Control`) and `SKGLControl` (GPU/OpenTK).

**Options:**
- [x] A. `SKControl` (software) for MVP.
- [ ] B. `SKGLControl` for MVP.
- [ ] C. Custom HWND/Skia surface.

**Recommendation:** A.
**Impact:** A is lowest risk and matches 2D terminal rendering needs; B adds OpenTK/GPU/context-loss complexity and v3 constructor changes.
Comment/Reason: **Decided (2026-12-30, per Q1 answer review):** use software `SKControl` (simpler/more compatible). `SKGLControl` remains out of MVP scope.

## Q3. Target framework

**Context:** Repo currently targets `net10.0` in samples and uses modern .NET; WinForms requires Windows TFM.

**Options:**
- [x] A. `net10.0-windows` (align with repo/sample baseline).
- [ ] B. `net8.0-windows` (broader consumer reach).
- [ ] C. Multi-target (e.g. `net8.0-windows;net10.0-windows`).

**Recommendation:** A for first MVP, consider C if package consumers need it.
**Impact:** A minimizes initial friction; C increases build/test matrix.
Comment/Reason: **Decided (2026-12-30, user confirmed):** use `net10.0-windows`. Implementation note (T2): `SkiaSharp.Views.WindowsForms` 3.119.4 ships modern assets only for `net10.0-windows10.0.19041`, so the project TFM is `net10.0-windows10.0.19041.0` (same Windows target with the Windows 10 2004 platform floor required to avoid net462 fallback assets).

## Q4. Bridge reuse strategy

**Context:** `TerminalBridge` is Avalonia-namespaced but has no Avalonia UI dependency. Duplicating it risks drift; moving it is a small API/layout refactor.

**Options:**
- [x] A. Extract/move reusable bridge to shared neutral location (preferred if low-risk) and keep compatibility.
- [ ] B. Duplicate minimal bridge logic in WinForms MVP, then consolidate.
- [ ] C. Reference Avalonia bridge directly from WinForms (bad dependency direction).

**Recommendation:** A, fallback to B if move causes packaging/API churn.
**Impact:** A reduces drift; B ships faster but creates maintenance debt.
Comment/Reason: **Decided (2026-12-30, user acknowledged):** option A, clean move into existing core project (no new DLL). Location: `src/XtermSharp.Net/Bridge/TerminalBridge.cs` + `SearchMatchInfo.cs`, namespace `XtermSharp.Net.Bridge`. Avalonia/WinForms both reference core; update Avalonia usings/compat as needed (breaking namespace move acceptable in 0.2.x, record in changelog).

## Q5. IME parity target for MVP

**Context:** Microsoft Learn confirms `WM_IME_COMPOSITION` result/comp strings. Full preedit overlay is extra work.

**Options:**
- [x] A. MVP: committed text (`GCS_RESULTSTR`) correct; no duplicate sends; preedit overlay deferred but documented.
- [ ] B. Full IME parity including preedit overlay/caret positioning in MVP.
- [ ] C. Ignore IME for MVP.

**Recommendation:** A.
**Impact:** A covers real input correctness risk first; B increases schedule risk; C is unacceptable for parity.
Comment/Reason: Planning default (confirm before implementation). C is rejected. Implementation note (T13): Phase 1 ships committed `GCS_RESULTSTR` text only with duplicate-suppression guards (`GCS_RESULTSTR` masked/consumed before `DefWindowProc`, `WM_IME_CHAR` swallowed). Inline Skia preedit overlay + `GCS_COMPSTR`/`GCS_CURSORPOS` rendering remains a documented follow-up; the OS native composition window is positioned via `ImmSetCompositionWindow`.

## Q8. IME backend / integration approach

**Context:** Q1 answer proposed IMM32-based `WndProc` handling (`ImmGetContext`/`ImmGetCompositionStringW`/`ImmSetCompositionWindow`, `GCS_RESULTSTR` consume/mask) and noted TSF as more complex. User reviewed answer and selected simpler/more compatible path.

**Options:**
- [x] A. IMM32 (`imm32`) + software `SKControl` (simpler/more compatible MVP path).
- [ ] B. TSF-based integration.
- [ ] C. Hybrid/other.

**Recommendation:** A.
**Impact:** A matches WinForms HWND/`WndProc` model and minimizes moving parts; TSF may offer richer behavior but adds complexity/risk for MVP.
Comment/Reason: **Decided (2026-12-30, user choice after Q1 answer):** go with simpler and more compatible alternative patch: IMM32 and software SKControl.

## Q6. Sample demo scope

**Context:** User requested a simple demo in `XtermSharp.Net/samples` for this integration.

**Options:**
- [x] A. `samples/XtermSharp.Net.WinForms.Demo` with in-process echo transport only (no SSH/PTY), mirroring Avalonia demo.
- [ ] B. Echo demo plus SSH/PTY sample.
- [ ] C. No sample (not acceptable; conflicts with requested scope).

**Recommendation:** A.
**Impact:** A satisfies requested scope with minimal risk and no external deps.
Comment/Reason: Planning default selected to match user request ("simple demo for this integration"). Option C is out of scope.

## Q7. Input shortcut parity

**Context:** Avalonia demo/control handles clipboard/search/zoom behaviors; WinForms MVP needs a clear baseline.

**Options:**
- [x] A. MVP shortcuts: copy/paste/select-all basics + typed/VT keys + mouse wheel; document any differences vs Avalonia.
- [ ] B. Full Avalonia shortcut parity in MVP (search/zoom/custom keybinding surface).
- [ ] C. Minimal typing only.

**Recommendation:** A.
**Impact:** A gives usable terminal demo; B expands scope.
Comment/Reason: Planning default (confirm before implementation). Full parity can be follow-up if needed.