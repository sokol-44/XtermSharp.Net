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
## Notes

- Remaining planned lazy packs (scripts/CJK/emoji: Noto Sans Thai/Cherokee/Mongolian, Noto Sans Mono CJK JP, Noto Color Emoji CBDT/bitmap) are declared in ont-manifest.json but not all bundled yet in this workspace session. Additional lazy packs
  plan but may be added in follow-up commits with their own license texts,
  source versions, and SHA-256 entries in `font-manifest.json`.
- No Reserved Font Name (RFN) applies to the unmodified DejaVu Sans Mono file.
  Any future modified/subset font must use an RFN-safe name and record its
  provenance here.
