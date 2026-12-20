# Third-Party Font Notices

This package bundles font files for terminal rendering. Source provenance and
SHA-256 hashes are recorded in `font-manifest.json`.

## XSTermBase (base pack, primary, modified subset)

- Output file: `Assets/term-base.ttf`
- Output family/name (RFN-safe): `XSTermBase` / `XSTermBase-Regular`
- Upstream source: DejaVu Sans Mono (DejaVu fonts 2.37)
- Upstream source URL: https://github.com/dejavu-fonts/dejavu-fonts
- Upstream source file: `tools/fonts/sources/DejaVuSansMono.ttf`
- Upstream SHA-256: `b4a6c3e4faab8773f4ff761d56451646409f29abedd68f05d38c2df667d3c582`
- Output SHA-256: see `font-manifest.json`
- Copyright: Copyright (c) 2003 by Bitstream, Inc. All Rights Reserved.
  DejaVu changes are in public domain. See license text.
- License: DejaVu Fonts License (Bitstream Vera + Arev/public-domain additions)
- License file: `Licenses/DejaVu-LICENSE.txt`
- Modified: yes (subsetted for terminal base ranges; RFN-safe renamed; hinting/metrics preserved)

## Symbols Nerd Font Mono (symbols/PUA pack, lazy, unmodified)

- Source: https://github.com/ryanoasis/nerd-fonts
- Release asset: https://github.com/ryanoasis/nerd-fonts/releases/download/v3.5.1/NerdFontsSymbolsOnly.zip
- Version: v3.5.1 (NerdFontsSymbolsOnly)
- File: `Assets/SymbolsNerdFontMono-Regular.ttf`
- SHA-256: `fe471e538392f51910faab985fa8e192a39dd3426125edd15b71b3680df0e749`
- License: MIT (Nerd Fonts project; upstream glyph sets may carry their own licenses per Nerd Fonts docs)
- License file: `Licenses/NerdFontsSymbolsOnly-LICENSE.txt`
- Modified: no

## Noto Sans Thai / Cherokee / Mongolian (scripts pack, lazy, unmodified)

- Source: https://github.com/notofonts/notofonts.github.io (hinted TTF static instances)
- Versions: notofonts.github.io snapshot downloaded 2026-12-20
- Files / SHA-256:
  - `Assets/NotoSansThai-Regular.ttf` = `61cf814eec46b294d6ea4401ac295d0cecd5207bd2331dcc5a15e7301d30ee44`
  - `Assets/NotoSansCherokee-Regular.ttf` = `c052352137ae8d283840a0e2991a675d47859d8fdbae5726d373d4f0d97a8c87`
  - `Assets/NotoSansMongolian-Regular.ttf` = `10f9066fe5cedcaa41c17d471bcadc7fb22880ce81ff2c06578671768ff44fbb`
- License: SIL Open Font License 1.1 (`Licenses/NotoSansThai-OFL.txt`, `NotoSansCherokee-OFL.txt`, `NotoSansMongolian-OFL.txt`)
- Modified: no

## XSTermCJKJP (CJK pack, lazy, modified subset)

- Output file: `Assets/term-cjk-jp.otf`
- Output family/name (RFN-safe): `XSTermCJKJP` / `XSTermCJKJP-Regular`
- Upstream source: Noto Sans Mono CJK JP (notofonts/noto-cjk Sans2.004)
- Upstream source URL: https://github.com/notofonts/noto-cjk/releases/tag/Sans2.004
- Upstream source file: `tools/fonts/sources/NotoSansMonoCJKjp-Regular.otf`
- Upstream SHA-256: `4d01725be822d144cf9a56ade981e6fb920cd7a610b8fc24cc601a920beea5b9`
- Output SHA-256: see `font-manifest.json`
- License: SIL Open Font License 1.1 (`Licenses/NotoSansMonoCJKjp-LICENSE.txt`)
- Modified: yes (subsetted for terminal CJK ranges; base-overlap codepoints excluded; RFN-safe renamed)

## XSTermEmoji (emoji pack, lazy, modified subset)

- Output file: `Assets/term-emoji.ttf`
- Output family/name (RFN-safe): `XSTermEmoji` / `XSTermEmoji-Regular`
- Upstream source: Noto Color Emoji v2.034 (Unicode 14.0, CBDT/bitmap)
- Upstream source URL: https://github.com/googlefonts/noto-emoji/raw/v2.034/fonts/NotoColorEmoji.ttf
- Upstream source file: `tools/fonts/sources/NotoColorEmoji.ttf`
- Upstream SHA-256: `bf2a8506b80614ba190a34c7b037af1269a7d614fe9f3b613cc15cdeec6f814b`
- Output SHA-256: see `font-manifest.json`
- License: SIL Open Font License 1.1 (`Licenses/NotoColorEmoji-LICENSE.txt`)
- Modified: yes (subsetted for terminal emoji ranges; CBDT/CBLC preserved; RFN-safe renamed)

## Notes

- Modified/subset SIL OFL fonts use RFN-safe names and do not use upstream Reserved Font Names.
- Full license texts are included in `Licenses/`.
- Build/provenance: `tools/fonts/build-font-packs.py` (`fonttools`), `tools/fonts/verify-font-manifest.ps1`, and `font-manifest.json`.
