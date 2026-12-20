# Question 

What about licence(s) of that preparet fonts ? is readme with information (with referece to source) could be enough ? or we should add source files (with instructions how we made our set) too ?

# Answer

Short answer: **No, a README with just links is not enough** to comply with the licenses of the fonts you are modifying and subsetting. **Yes, you should include the full original license texts**, and while including your build script/instructions isn't strictly forced by every license, **it is strongly recommended (and good practice)**.

Here is how the exact licenses of the fonts in this project apply to your custom subsetted/merged font packs (`term-base.ttf`, `term-scripts.ttf`, `term-cjk.otf`, etc.):

### 1. Why a README with Links Isn't Enough

The project's fonts are primarily under **SIL OFL 1.1**, **Bitstream Vera / Public Domain (DejaVu)**, and **Public Domain / CC0 (Fixedsys Excelsior 3.01)**.

* **SIL OFL 1.1** (Inconsolata, JetBrains Mono, Source Code Pro, Noto Sans family, Cascadia Mono, Iosevka):
* **Full License Text Required:** Section 1 requires that every copy or modified version of the font **must be accompanied by the full copyright notice and the full SIL OFL 1.1 license text**—a link in a README does not satisfy this. You already follow this pattern in `src/CsSshClient.Desktop/Fonts/licenses/`.
* **Modified Versions & Reserved Font Names (RFN):** When you subset or merge fonts with `pyftsubset` or `fonttools merge`, you are creating a **Modified Version**. Under SIL OFL 1.1 Section 3, a Modified Version **cannot use any Reserved Font Name (RFN)** declared by the original author (for example, `Source Code Pro` declares `"Source"` as a Reserved Font Name). Naming your output files and internal OpenType `name` table entries something neutral like `term-base`, `term-scripts`, `term-symbols`, and `term-cjk` avoids violating RFNs.
* **No Re-licensing:** Modified versions of OFL fonts **must remain under SIL OFL 1.1** (they cannot be bundled under your app's MIT license).
* **Bitstream Vera / Arev / Public Domain** (`DejaVuSansMono.ttf`):
* Requires keeping the copyright notice and license disclaimer intact with the redistributed font, and forbids using the original author's/family's name in a way that implies endorsement of a modified version.
* **Public Domain / CC0** (`FSEX301.ttf`):
* No legal restrictions, though keeping the attribution file (`src/CsSshClient.Desktop/Fonts/licenses/FixedsysExcelsior-PD-CC0.txt`) is already established in your repo.

### 2. What You Should Put in Your Repository

To be 100% legally compliant and maintainable, structure your font directory like this:

```text
XtermSharp.Net/src/XtermSharp.Net.Fonts.Universal/Assets
├── term-base.ttf
├── term-symbols.ttf
├── term-scripts.ttf
├── term-cjk.otf
├── licenses/
│   ├── OFL-1.1.txt                       # Full SIL OFL 1.1 license text
│   ├── DejaVu-License.txt                # Full Bitstream Vera / Arev / DejaVu license
│   └── FixedsysExcelsior-PD-CC0.txt      # Existing attribution file
├── THIRD_PARTY_NOTICES.md                # Lists each pack, exact source fonts, URLs/commits, and copyright notices
└── build-fonts.py (or build-fonts.sh)    # Your exact pyftsubset / fonttools merge recipe
```

### 3. Should You Include the Original Source Font Files?

* **You do NOT need to commit the original unmodified `.ttf`/`.otf` files** to your Git repository (doing so would bloat the repo with tens of megabytes of CJK/Emoji fonts).
* **Instead, include a reproducible build script (`build-fonts.sh` / `build-fonts.py`)** alongside `THIRD_PARTY_NOTICES.md` that records:
1. The exact upstream repository URL and **version / Git commit hash** (just as your `docs/references.md` already does for Inconsolata, JetBrains Mono, and Source Code Pro).
2. The exact `pyftsubset` Unicode ranges and `fonttools merge` commands used to generate each pack.
3. The renaming step that updates the internal OpenType `name` table so no Reserved Font Names are carried over.

That way, your shipped app and repository satisfy every distribution requirement of SIL OFL 1.1 and Bitstream Vera without bloating Git, and anyone (including future you or a coding agent) can regenerate or update the font packs reproducibly.

