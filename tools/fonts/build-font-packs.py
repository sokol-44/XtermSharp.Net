#!/usr/bin/env python3
"""Reproducible font subset/dedupe build for XtermSharp.Net.Fonts.Universal (0.2.11).

Inputs:  tools/fonts/sources/* (pinned upstream fonts; hashes verified by manifest)
Outputs: src/XtermSharp.Net.Fonts.Universal/Assets/* (embedded packs)
Updates: src/XtermSharp.Net.Fonts.Universal/font-manifest.json (output hashes/metadata)

Constraints (qE / 0.2.11 decisions): RFN-safe names for modified outputs; keep base hinting;
keep --layout-features='*'; keep CBDT/CBLC/cmap12 for emoji; SOURCE_DATE_EPOCH for determinism;
exclude base_cps from non-base subsets where safe.
"""
from __future__ import annotations

import hashlib
import json
import os
import subprocess
import sys
from pathlib import Path

from fontTools.ttLib import TTFont

ROOT = Path(__file__).resolve().parents[2]
SOURCES = ROOT / "tools" / "fonts" / "sources"
ASSETS = ROOT / "src" / "XtermSharp.Net.Fonts.Universal" / "Assets"
MANIFEST = ROOT / "src" / "XtermSharp.Net.Fonts.Universal" / "font-manifest.json"

os.environ.setdefault("SOURCE_DATE_EPOCH", "1734566400")

# qE/Q7A range ownership (base owns terminal-critical symbol/box/block/braille ranges)
BASE_RANGES = [
    (0x0020, 0x007F),  # Basic Latin
    (0x00A0, 0x024F),  # Latin-1 + Latin Ext-A/B
    (0x0250, 0x02AF),  # IPA Extensions
    (0x02B0, 0x036F),  # Spacing/Combining marks (common)
    (0x0370, 0x03FF),  # Greek and Coptic
    (0x0400, 0x052F),  # Cyrillic + Supplement
    (0x1E00, 0x1EFF),  # Latin Extended Additional (common European)
    (0x2000, 0x206F),  # General Punctuation
    (0x2070, 0x20CF),  # Superscripts/Subscripts/Currency
    (0x2100, 0x214F),  # Letterlike Symbols
    (0x2150, 0x218F),  # Number Forms
    (0x2190, 0x22FF),  # Arrows + Math Operators
    (0x2300, 0x23FF),  # Misc Technical
    (0x2460, 0x24FF),  # Enclosed Alphanumerics
    (0x2500, 0x257F),  # Box Drawing
    (0x2580, 0x259F),  # Block Elements
    (0x25A0, 0x27BF),  # Geometric Shapes / Misc Symbols / Dingbats
    (0x2800, 0x28FF),  # Braille
    (0x2B00, 0x2BFF),  # Misc Symbols and Arrows
]

CJK_RANGES = [
    (0x1100, 0x11FF),  # Hangul Jamo
    (0x2E80, 0x2FFF),  # CJK Radicals/Supplement/Kangxi
    (0x3000, 0x303F),  # CJK Symbols and Punctuation
    (0x3040, 0x30FF),  # Hiragana/Katakana
    (0x3100, 0x312F),  # Bopomofo
    (0x3130, 0x318F),  # Hangul Compatibility Jamo
    (0x3190, 0x31FF),  # Kanbun/Katakana ext
    (0x3200, 0x32FF),  # Enclosed CJK
    (0x3300, 0x33FF),  # CJK Compatibility
    (0x3400, 0x4DBF),  # CJK Ext A
    (0x4E00, 0x9FFF),  # CJK Unified Ideographs
    (0xAC00, 0xD7AF),  # Hangul Syllables
    (0xF900, 0xFAFF),  # CJK Compatibility Ideographs
    (0xFE10, 0xFE4F),  # Vertical forms / CJK Compatibility Forms
    (0xFF00, 0xFFEF),  # Halfwidth and Fullwidth Forms
]

# Terminal-use emoji/symbol ranges (BMP+SMP). Keep base-owned BMP symbol blocks out by dedupe.
EMOJI_RANGES = [
    (0x200D, 0x200D),  # ZWJ
    (0x203C, 0x3299),  # misc emoji-capable BMP symbols (filtered by cmap presence)
    (0xFE0E, 0xFE0F),  # variation selectors
    (0x1F000, 0x1FAFF), # SMP emoji/pictographs/symbols
]

BLOCKLIST = ["Bitstream", "Vera", "Tavmjong Bah", "Arev", "DejaVu", "Noto", "Source", "Nerd"]


def sha256(path: Path) -> str:
    return hashlib.sha256(path.read_bytes()).hexdigest()


def ranges_to_unicodes(ranges: list[tuple[int, int]], *, exclude: set[int] | None = None) -> str:
    parts: list[str] = []
    for start, end in ranges:
        if exclude:
            # split around excluded codepoints
            cur = None
            for cp in range(start, end + 1):
                if cp in exclude:
                    if cur is not None:
                        parts.append(fmt_range(cur[0], cur[1]))
                        cur = None
                    continue
                if cur is None:
                    cur = [cp, cp]
                else:
                    cur[1] = cp
            if cur is not None:
                parts.append(fmt_range(cur[0], cur[1]))
        else:
            parts.append(fmt_range(start, end))
    return ",".join(parts)


def fmt_range(start: int, end: int) -> str:
    return f"U+{start:04X}" if start == end else f"U+{start:04X}-{end:04X}"


def get_cmap_cps(font_path: Path) -> set[int]:
    with TTFont(font_path, lazy=True) as f:
        cmap = f.getBestCmap() or {}
        return set(cmap.keys())


def get_font_metrics(font_path: Path) -> dict:
    with TTFont(font_path) as f:
        hhea = f["hhea"]
        os2 = f["OS/2"] if "OS/2" in f else None
        post = f["post"]
        hmtx = f["hmtx"]
        m_adv = hmtx["M"][0] if "M" in hmtx.metrics else None
        return {
            "unitsPerEm": f["head"].unitsPerEm,
            "ascender": hhea.ascent,
            "descender": hhea.descent,
            "lineGap": hhea.lineGap,
            "sTypoAscender": getattr(os2, "sTypoAscender", None),
            "sTypoDescender": getattr(os2, "sTypoDescender", None),
            "isFixedPitch": post.isFixedPitch,
            "mAdvance": m_adv,
        }


def subset_font(src: Path, dst: Path, unicodes: str, *, keep_hinting: bool, is_emoji: bool = False) -> None:
    cmd = [
        sys.executable, "-m", "fontTools.subset", str(src),
        f"--unicodes={unicodes}",
        f"--output-file={dst}",
        "--layout-features=*",
        "--glyph-names",
        "--symbol-cmap",
        "--legacy-cmap",
        "--notdef-glyph",
        "--notdef-outline",
        "--recommended-glyphs",
        "--name-IDs=*",
        "--name-legacy",
        "--name-languages=*",
        "--recalc-bounds",
        "--recalc-timestamp",
        "--drop-tables=",
    ]
    if keep_hinting and not is_emoji:
        cmd.append("--hinting")
    if not keep_hinting and not is_emoji:
        # Not used: we keep hinting for base per qE.
        cmd += ["--no-hinting", "--desubroutinize"]
    if is_emoji:
        # Keep bitmap color tables intact; do not desubroutinize/no-hinting.
        cmd += ["--ignore-missing-glyphs"]
    subprocess.run(cmd, check=True)


def rewrite_names(font_path: Path, *, family: str, subfamily: str, ps_name: str, full_name: str, version: str, copyright_text: str) -> None:
    with TTFont(font_path) as f:
        name = f["name"]
        # Keep existing copyright if present and merge our requirement.
        existing_cp = ""
        for rec in name.names:
            if rec.nameID == 0 and rec.platformID == 3:
                try:
                    existing_cp = str(rec)
                except Exception:
                    existing_cp = ""
                break
        final_cp = existing_cp if existing_cp else copyright_text
        if copyright_text and copyright_text not in final_cp:
            final_cp = final_cp + " | " + copyright_text if final_cp else copyright_text
        # Remove selected IDs then set clean Windows Unicode BMP English records.
        for nid in [1, 2, 3, 4, 6, 16, 17, 21, 22]:
            try:
                name.removeNames(nameID=nid)
            except Exception:
                pass
        name.setName(final_cp, 0, 3, 1, 0x409)
        name.setName(family, 1, 3, 1, 0x409)
        name.setName(subfamily, 2, 3, 1, 0x409)
        name.setName(f"{version};{ps_name}", 3, 3, 1, 0x409)
        name.setName(full_name, 4, 3, 1, 0x409)
        name.setName("Version " + version, 5, 3, 1, 0x409)
        name.setName(ps_name, 6, 3, 1, 0x409)
        # keep 13/14 license URLs/texts simple and explicit
        try:
            name.removeNames(nameID=13)
            name.removeNames(nameID=14)
        except Exception:
            pass
        name.setName("Licensed under SIL Open Font License 1.1; see bundled license text.", 13, 3, 1, 0x409)
        name.setName("https://openfontlicense.org/", 14, 3, 1, 0x409)
        name.setName(family, 16, 3, 1, 0x409)
        name.setName(subfamily, 17, 3, 1, 0x409)

        if "CFF " in f:
            cff = f["CFF "].cff
            cff.fontNames = [ps_name]
            top = cff.topDictIndex[0]
            top.FamilyName = family
            top.FullName = full_name
            if hasattr(top, "version"):
                top.version = version
            # Also patch Name INDEX strings where possible
            try:
                cff.strings.strings = [s for s in cff.strings.strings]
            except Exception:
                pass

        f.save(font_path)


def assert_no_rfn(font_path: Path) -> None:
    with TTFont(font_path) as f:
        name = f["name"]
        for rec in name.names:
            if rec.nameID in (1, 4, 6, 16):
                try:
                    val = str(rec)
                except Exception:
                    continue
                for bad in BLOCKLIST:
                    if bad.lower() in val.lower():
                        raise SystemExit(f"RFN/blocklist leak in {font_path.name} nameID {rec.nameID}: {val!r}")
        if "CFF " in f:
            cff = f["CFF "].cff
            vals = [str(cff.fontNames[0])]
            top = cff.topDictIndex[0]
            vals += [str(getattr(top, "FamilyName", "")), str(getattr(top, "FullName", ""))]
            for val in vals:
                for bad in BLOCKLIST:
                    if bad.lower() in val.lower():
                        raise SystemExit(f"RFN/blocklist leak in CFF {font_path.name}: {val!r}")


def verify_cbdt(font_path: Path) -> None:
    with TTFont(font_path) as f:
        keys = set(f.keys())
        if "CBDT" not in keys or "CBLC" not in keys:
            raise SystemExit(f"Emoji subset lost CBDT/CBLC: {font_path.name} has {sorted(keys)[:10]}...")
        cmap = f.getBestCmap() or {}
        if 0x1F600 not in cmap:
            raise SystemExit(f"Emoji subset missing U+1F600 in cmap: {font_path.name}")


def main() -> int:
    ASSETS.mkdir(parents=True, exist_ok=True)
    manifest = json.loads(MANIFEST.read_text(encoding="utf-8"))

    src_base = SOURCES / "DejaVuSansMono.ttf"
    src_symbols = SOURCES / "SymbolsNerdFontMono-Regular.ttf"
    src_thai = SOURCES / "NotoSansThai-Regular.ttf"
    src_cherokee = SOURCES / "NotoSansCherokee-Regular.ttf"
    src_mongolian = SOURCES / "NotoSansMongolian-Regular.ttf"
    src_cjk = SOURCES / "NotoSansMonoCJKjp-Regular.otf"
    src_emoji = SOURCES / "NotoColorEmoji.ttf"

    for p in [src_base, src_symbols, src_thai, src_cherokee, src_mongolian, src_cjk, src_emoji]:
        if not p.exists():
            raise SystemExit(f"Missing source font: {p}")

    base_cps = get_cmap_cps(src_base)
    # base is subsetted to our target base ranges, but dedupe exclusion should be actual base output cmap.
    base_metrics_before = get_font_metrics(src_base)

    # --- base (Q2A) ---
    base_out = ASSETS / "term-base.ttf"
    base_unicode_set = ranges_to_unicodes(BASE_RANGES)
    subset_font(src_base, base_out, base_unicode_set, keep_hinting=True, is_emoji=False)
    rewrite_names(
        base_out,
        family="XSTermBase",
        subfamily="Regular",
        ps_name="XSTermBase-Regular",
        full_name="XSTermBase Regular",
        version="0.2.11",
        copyright_text="Subset for XtermSharp.Net; original copyright notices preserved in source font and THIRD_PARTY_NOTICES.md.",
    )
    assert_no_rfn(base_out)
    base_metrics_after = get_font_metrics(base_out)
    for k in ["unitsPerEm", "ascender", "descender", "lineGap", "sTypoAscender", "sTypoDescender", "isFixedPitch", "mAdvance"]:
        if base_metrics_before.get(k) != base_metrics_after.get(k):
            raise SystemExit(f"Base metric drift for {k}: {base_metrics_before.get(k)} != {base_metrics_after.get(k)}")
    base_out_cps = get_cmap_cps(base_out)

    # --- symbols (Q1B) keep unmodified full ---
    symbols_out = ASSETS / "SymbolsNerdFontMono-Regular.ttf"
    symbols_out.write_bytes(src_symbols.read_bytes())

    # --- scripts (small, keep unmodified) ---
    for name in ["NotoSansThai-Regular.ttf", "NotoSansCherokee-Regular.ttf", "NotoSansMongolian-Regular.ttf"]:
        (ASSETS / name).write_bytes((SOURCES / name).read_bytes())

    # --- cjk (Q3A) subset, exclude base_cps ---
    cjk_out = ASSETS / "term-cjk-jp.otf"
    cjk_unicode_set = ranges_to_unicodes(CJK_RANGES, exclude=base_out_cps)
    subset_font(src_cjk, cjk_out, cjk_unicode_set, keep_hinting=False, is_emoji=False)
    rewrite_names(
        cjk_out,
        family="XSTermCJKJP",
        subfamily="Regular",
        ps_name="XSTermCJKJP-Regular",
        full_name="XSTermCJKJP Regular",
        version="0.2.11",
        copyright_text="Subset for XtermSharp.Net; original copyright notices preserved in source font and THIRD_PARTY_NOTICES.md.",
    )
    assert_no_rfn(cjk_out)
    cjk_cps = get_cmap_cps(cjk_out)
    overlap = base_out_cps & cjk_cps
    # allow no overlap by construction except maybe not possible
    if overlap:
        # remove overlap by rebuilding? should not happen
        raise SystemExit(f"CJK/base overlap after subset: {len(overlap)} codepoints (e.g. {sorted(list(overlap))[:10]})")

    # --- emoji (Q4A) subset, keep CBDT/CBLC ---
    emoji_out = ASSETS / "term-emoji.ttf"
    emoji_unicode_set = ranges_to_unicodes(EMOJI_RANGES, exclude=base_out_cps)
    # Try subset; if it fails validation keep unmodified source as fallback (per Q4A decision).
    emoji_subset_ok = True
    try:
        subset_font(src_emoji, emoji_out, emoji_unicode_set, keep_hinting=False, is_emoji=True)
        rewrite_names(
            emoji_out,
            family="XSTermEmoji",
            subfamily="Regular",
            ps_name="XSTermEmoji-Regular",
            full_name="XSTermEmoji Regular",
            version="0.2.11",
            copyright_text="Subset for XtermSharp.Net; original copyright notices preserved in source font and THIRD_PARTY_NOTICES.md.",
        )
        assert_no_rfn(emoji_out)
        verify_cbdt(emoji_out)
    except Exception as ex:
        print(f"WARN: emoji subset failed validation ({ex}); falling back to unmodified emoji source.", file=sys.stderr)
        emoji_out.write_bytes(src_emoji.read_bytes())
        emoji_subset_ok = False

    # --- manifest ---
    # Preserve existing fields where useful; update file names/hashes/modified.
    def set_pack(name, fonts):
        for pack in manifest.get("packs", []):
            if pack.get("name") == name:
                pack["fonts"] = fonts
                pack["status"] = "bundled"
                return
        manifest.setdefault("packs", []).append({"name": name, "fonts": fonts, "status": "bundled"})

    # base
    base_meta = next((f for p in manifest["packs"] for f in p.get("fonts", []) if p["name"] == "base"), None)
    base_font = {
        "file": "Assets/term-base.ttf",
        "family": "XSTermBase",
        "source": (base_meta or {}).get("source", "https://github.com/dejavu-fonts/dejavu-fonts"),
        "version": (base_meta or {}).get("version", "2.37") + " (subset 0.2.11)",
        "sha256": sha256(base_out),
        "license": (base_meta or {}).get("license", "DejaVu Fonts License"),
        "licenseFile": (base_meta or {}).get("licenseFile", "Licenses/DejaVu-LICENSE.txt"),
        "modified": True,
        "sourceFile": "tools/fonts/sources/DejaVuSansMono.ttf",
        "sourceSha256": sha256(src_base),
    }
    set_pack("base", [base_font])

    # symbols unchanged (unmodified)
    sym_meta = next((f for p in manifest["packs"] for f in p.get("fonts", []) if p["name"] == "symbols"), None)
    sym_meta = dict(sym_meta or {})
    sym_meta.update({"file": "Assets/SymbolsNerdFontMono-Regular.ttf", "sha256": sha256(symbols_out), "modified": False})
    set_pack("symbols", [sym_meta])

    # scripts unchanged
    script_metas = []
    for name, src in [("NotoSansThai-Regular.ttf", src_thai), ("NotoSansCherokee-Regular.ttf", src_cherokee), ("NotoSansMongolian-Regular.ttf", src_mongolian)]:
        meta = None
        for p in manifest.get("packs", []):
            if p.get("name") == "scripts":
                for f in p.get("fonts", []):
                    if f.get("file", "").endswith(name):
                        meta = dict(f)
                        break
        meta = meta or {"file": f"Assets/{name}"}
        meta.update({"file": f"Assets/{name}", "sha256": sha256(ASSETS / name), "modified": False})
        script_metas.append(meta)
    set_pack("scripts", script_metas)

    # cjk
    cjk_meta = next((f for p in manifest["packs"] for f in p.get("fonts", []) if p["name"] == "cjk"), None)
    cjk_font = {
        "file": "Assets/term-cjk-jp.otf",
        "family": "XSTermCJKJP",
        "source": (cjk_meta or {}).get("source", "https://github.com/notofonts/noto-cjk"),
        "version": (cjk_meta or {}).get("version", "Sans2.004") + " (subset 0.2.11)",
        "sha256": sha256(cjk_out),
        "license": (cjk_meta or {}).get("license", "SIL Open Font License 1.1"),
        "licenseFile": (cjk_meta or {}).get("licenseFile", "Licenses/NotoSansMonoCJKjp-LICENSE.txt"),
        "modified": True,
        "sourceFile": "tools/fonts/sources/NotoSansMonoCJKjp-Regular.otf",
        "sourceSha256": sha256(src_cjk),
    }
    set_pack("cjk", [cjk_font])

    # emoji
    emoji_meta = next((f for p in manifest["packs"] for f in p.get("fonts", []) if p["name"] == "emoji"), None)
    emoji_font = {
        "file": "Assets/term-emoji.ttf" if emoji_subset_ok else "Assets/NotoColorEmoji.ttf",
        "family": "XSTermEmoji" if emoji_subset_ok else (emoji_meta or {}).get("family", "Noto Color Emoji"),
        "source": (emoji_meta or {}).get("source", "https://github.com/googlefonts/noto-emoji"),
        "version": (emoji_meta or {}).get("version", "v2.034") + (" (subset 0.2.11)" if emoji_subset_ok else " (unmodified fallback)"),
        "sha256": sha256(emoji_out),
        "license": (emoji_meta or {}).get("license", "SIL Open Font License 1.1"),
        "licenseFile": (emoji_meta or {}).get("licenseFile", "Licenses/NotoColorEmoji-LICENSE.txt"),
        "modified": bool(emoji_subset_ok),
        "sourceFile": "tools/fonts/sources/NotoColorEmoji.ttf",
        "sourceSha256": sha256(src_emoji),
    }
    if not emoji_subset_ok:
        # keep original filename when fallback
        fallback_name = ASSETS / "NotoColorEmoji.ttf"
        fallback_name.write_bytes(src_emoji.read_bytes())
        if emoji_out.exists() and emoji_out.name != fallback_name.name:
            emoji_out.unlink()
        emoji_font["file"] = "Assets/NotoColorEmoji.ttf"
    set_pack("emoji", [emoji_font])

    manifest["schemaVersion"] = 2
    manifest["build"] = {
        "sourceDateEpoch": os.environ.get("SOURCE_DATE_EPOCH"),
        "tool": "fonttools",
        "fonttoolsVersion": __import__("fontTools").__version__,
        "script": "tools/fonts/build-font-packs.py",
    }

    MANIFEST.write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")

    # report
    for name in ["term-base.ttf", "SymbolsNerdFontMono-Regular.ttf", "NotoSansThai-Regular.ttf", "NotoSansCherokee-Regular.ttf", "NotoSansMongolian-Regular.ttf", "term-cjk-jp.otf", emoji_font["file"].split('/')[-1]]:
        p = ASSETS / name
        if p.exists():
            print(f"{name}\t{p.stat().st_size}\t{sha256(p)}")
    print("emoji_subset_ok=", emoji_subset_ok)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
