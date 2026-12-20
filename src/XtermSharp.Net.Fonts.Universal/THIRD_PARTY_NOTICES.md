# Third-Party Font Notices

This package bundles font files for terminal rendering. Only unmodified upstream
fonts are shipped unless explicitly noted.

## DejaVu Sans Mono (primary/base pack)

- Source: https://dejavu-fonts.github.io/
- Upstream: https://github.com/dejavu-fonts/dejavu-fonts
- Version: 2.37 (as packaged in this repo source asset)
- File: `Assets/DejaVuSansMono.ttf`
- SHA-256: `b4a6c3e4faab8773f4ff761d56451646409f29abedd68f05d38c2df667d3c582`
- Copyright: Copyright (c) 2003 by Bitstream, Inc. All Rights Reserved.
  DejaVu changes are in public domain. See license text.
- License: DejaVu Fonts License (Bitstream Vera + Arev/public-domain additions)
- License file: `Licenses/DejaVu-LICENSE.txt`
- Modified: no (unmodified upstream binary as obtained)


## Symbols Nerd Font Mono (symbols/PUA pack, lazy)

- Source: https://github.com/ryanoasis/nerd-fonts
- Release asset: https://github.com/ryanoasis/nerd-fonts/releases/download/v3.5.1/NerdFontsSymbolsOnly.zip
- Version: v3.5.1 (NerdFontsSymbolsOnly)
- File: Assets/SymbolsNerdFontMono-Regular.ttf
- SHA-256: e471e538392f51910faab985fa8e192a39dd3426125edd15b71b3680df0e749
- License: MIT (Nerd Fonts project; upstream glyph sets may carry their own licenses per Nerd Fonts documentation)
- License file: Licenses/NerdFontsSymbolsOnly-LICENSE.txt
- Modified: no
## Noto Sans Thai / Cherokee / Mongolian (scripts pack, lazy)

- Source: https://github.com/notofonts/notofonts.github.io (hinted TTF static instances)
- Versions: notofonts.github.io snapshot downloaded 2026-12-20
- Files / SHA-256:
  - Assets/NotoSansThai-Regular.ttf = 61cf814eec46b294d6ea4401ac295d0cecd5207bd2331dcc5a15e7301d30ee44
  - Assets/NotoSansCherokee-Regular.ttf = c052352137ae8d283840a0e2991a675d47859d8fdbae5726d373d4f0d97a8c87
  - Assets/NotoSansMongolian-Regular.ttf = 10f9066fe5cedcaa41c17d471bcadc7fb22880ce81ff2c06578671768ff44fbb
- License: SIL Open Font License 1.1 (Licenses/NotoSansThai-OFL.txt, NotoSansCherokee-OFL.txt, NotoSansMongolian-OFL.txt)
- Modified: no

## Noto Sans Mono CJK JP (CJK pack, lazy)

- Source: https://github.com/notofonts/noto-cjk/releases/tag/Sans2.004
- Asset: 11_NotoSansMonoCJKjp.zip / NotoSansMonoCJKjp-Regular.otf
- Version: Sans2.004 (JP variant; regional Han glyph style = Japanese)
- File: Assets/NotoSansMonoCJKjp-Regular.otf
- SHA-256: 4d01725be822d144cf9a56ade981e6fb920cd7a610b8fc24cc601a920beea5b9
- License: SIL Open Font License 1.1 (Licenses/NotoSansMonoCJKjp-LICENSE.txt)
- Modified: no (unmodified upstream)

## Noto Color Emoji (emoji pack, lazy)

- Source: https://github.com/googlefonts/noto-emoji (tag v2.034)
- File source URL: https://github.com/googlefonts/noto-emoji/raw/v2.034/fonts/NotoColorEmoji.ttf
- Version: v2.034 (Unicode 14.0, CBDT/bitmap)
- File: Assets/NotoColorEmoji.ttf
- SHA-256: f2a8506b80614ba190a34c7b037af1269a7d614fe9f3b613cc15cdeec6f814b
- License: SIL Open Font License 1.1 (Licenses/NotoColorEmoji-LICENSE.txt)
- Modified: no

## Notes


- All selected 0.2.10 packs are now bundled (base + symbols + scripts + CJK JP + emoji).
  plan but may be added in follow-up commits with their own license texts,
  source versions, and SHA-256 entries in `font-manifest.json`.
- No Reserved Font Name (RFN) applies to the unmodified DejaVu Sans Mono file.
  Any future modified/subset font must use an RFN-safe name and record its
  provenance here.
