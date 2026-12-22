using System;
using System.Collections.Generic;

namespace XtermSharp.Net.Fonts.Universal
{
    /// <summary>Metadata describing the bundled font collection (packs, build provenance).</summary>
    public sealed class FontsInfo
    {
        internal FontsInfo(int manifestSchemaVersion, FontBuildInfo build, IReadOnlyList<FontPackInfo> packs)
        {
            ManifestSchemaVersion = manifestSchemaVersion;
            Build = build;
            Packs = packs;
        }

        /// <summary>Schema version of the font manifest.</summary>
        public int ManifestSchemaVersion { get; }
        /// <summary>Build/provenance information for the font assets.</summary>
        public FontBuildInfo Build { get; }
        /// <summary>Font packs bundled in this package.</summary>
        public IReadOnlyList<FontPackInfo> Packs { get; }

        internal static FontsInfo Create()
        {
            return new FontsInfo(
                manifestSchemaVersion: 2,
                build: new FontBuildInfo(
                    sourceDateEpoch: "1734566400",
                    tool: "fonttools",
                    fontToolsVersion: "4.69.1",
                    script: "tools/fonts/build-font-packs.py"),
                packs: new[]
                {
                    new FontPackInfo(
                        name: "base",
                        primary: true,
                        lazy: false,
                        status: "bundled",
                        fonts: new[]
                        {
                            new FontFileInfo(
                                file: "Assets/term-base.ttf",
                                family: "XSTermBase",
                                source: "https://github.com/dejavu-fonts/dejavu-fonts",
                                version: "2.37 (subset 0.2.11)",
                                sha256: "1e3ec2e7318c032848fed069b59f8c189da44325a1b4081b148d5a86b07577de",
                                license: "DejaVu Fonts License",
                                licenseFile: "Licenses/DejaVu-LICENSE.txt",
                                modified: true,
                                rfnSafeNote: "Modified subset; renamed to RFN-safe family (XSTermBase). Does not use upstream Reserved Font Name.",
                                sourceFile: "tools/fonts/sources/DejaVuSansMono.ttf",
                                sourceSha256: "b4a6c3e4faab8773f4ff761d56451646409f29abedd68f05d38c2df667d3c582"),
                        }),
                    new FontPackInfo(
                        name: "symbols",
                        primary: false,
                        lazy: true,
                        status: "bundled",
                        fonts: new[]
                        {
                            new FontFileInfo(
                                file: "Assets/SymbolsNerdFontMono-Regular.ttf",
                                family: "Symbols Nerd Font Mono",
                                source: "https://github.com/ryanoasis/nerd-fonts/releases/download/v3.5.1/NerdFontsSymbolsOnly.zip",
                                version: "v3.5.1 (NerdFontsSymbolsOnly)",
                                sha256: "fe471e538392f51910faab985fa8e192a39dd3426125edd15b71b3680df0e749",
                                license: "MIT (Nerd Fonts project; upstream glyph sets have their own licenses per Nerd Fonts docs)",
                                licenseFile: "Licenses/NerdFontsSymbolsOnly-LICENSE.txt",
                                modified: false,
                                rfnSafeNote: "Unmodified upstream font; original name retained.",
                                sourceFile: string.Empty,
                                sourceSha256: string.Empty),
                        }),
                    new FontPackInfo(
                        name: "scripts",
                        primary: false,
                        lazy: true,
                        status: "bundled",
                        fonts: new[]
                        {
                            new FontFileInfo(
                                file: "Assets/NotoSansThai-Regular.ttf",
                                family: "Noto Sans Thai",
                                source: "https://github.com/notofonts/notofonts.github.io (fonts/NotoSansThai/hinted/ttf)",
                                version: "notofonts.github.io snapshot (downloaded 2026-12-20)",
                                sha256: "61cf814eec46b294d6ea4401ac295d0cecd5207bd2331dcc5a15e7301d30ee44",
                                license: "SIL Open Font License 1.1",
                                licenseFile: "Licenses/NotoSansThai-OFL.txt",
                                modified: false,
                                rfnSafeNote: "Unmodified upstream font; original name retained.",
                                sourceFile: string.Empty,
                                sourceSha256: string.Empty),
                            new FontFileInfo(
                                file: "Assets/NotoSansCherokee-Regular.ttf",
                                family: "Noto Sans Cherokee",
                                source: "https://github.com/notofonts/notofonts.github.io (fonts/NotoSansCherokee/hinted/ttf)",
                                version: "notofonts.github.io snapshot (downloaded 2026-12-20)",
                                sha256: "c052352137ae8d283840a0e2991a675d47859d8fdbae5726d373d4f0d97a8c87",
                                license: "SIL Open Font License 1.1",
                                licenseFile: "Licenses/NotoSansCherokee-OFL.txt",
                                modified: false,
                                rfnSafeNote: "Unmodified upstream font; original name retained.",
                                sourceFile: string.Empty,
                                sourceSha256: string.Empty),
                            new FontFileInfo(
                                file: "Assets/NotoSansMongolian-Regular.ttf",
                                family: "Noto Sans Mongolian",
                                source: "https://github.com/notofonts/notofonts.github.io (fonts/NotoSansMongolian/hinted/ttf)",
                                version: "notofonts.github.io snapshot (downloaded 2026-12-20)",
                                sha256: "10f9066fe5cedcaa41c17d471bcadc7fb22880ce81ff2c06578671768ff44fbb",
                                license: "SIL Open Font License 1.1",
                                licenseFile: "Licenses/NotoSansMongolian-OFL.txt",
                                modified: false,
                                rfnSafeNote: "Unmodified upstream font; original name retained.",
                                sourceFile: string.Empty,
                                sourceSha256: string.Empty),
                        }),
                    new FontPackInfo(
                        name: "cjk",
                        primary: false,
                        lazy: true,
                        status: "bundled",
                        fonts: new[]
                        {
                            new FontFileInfo(
                                file: "Assets/term-cjk-jp.otf",
                                family: "XSTermCJKJP",
                                source: "https://github.com/notofonts/noto-cjk/releases/download/Sans2.004/11_NotoSansMonoCJKjp.zip",
                                version: "Sans2.004 (subset 0.2.11)",
                                sha256: "2d4f3b939e262bee79409ac268d348a8f1e7da1309ae125d63f188bbbb330b8f",
                                license: "SIL Open Font License 1.1",
                                licenseFile: "Licenses/NotoSansMonoCJKjp-LICENSE.txt",
                                modified: true,
                                rfnSafeNote: "Modified subset; renamed to RFN-safe family (XSTermCJKJP). Does not use upstream Reserved Font Name.",
                                sourceFile: "tools/fonts/sources/NotoSansMonoCJKjp-Regular.otf",
                                sourceSha256: "4d01725be822d144cf9a56ade981e6fb920cd7a610b8fc24cc601a920beea5b9"),
                        }),
                    new FontPackInfo(
                        name: "emoji",
                        primary: false,
                        lazy: true,
                        status: "bundled",
                        fonts: new[]
                        {
                            new FontFileInfo(
                                file: "Assets/term-emoji.ttf",
                                family: "XSTermEmoji",
                                source: "https://github.com/googlefonts/noto-emoji/raw/v2.034/fonts/NotoColorEmoji.ttf",
                                version: "v2.034 (Unicode 14.0, CBDT/bitmap) (subset 0.2.11)",
                                sha256: "edc53d8300c09b4851b6da86c7d4b82de60441aab25a069d5db9ca43b219c8c8",
                                license: "SIL Open Font License 1.1",
                                licenseFile: "Licenses/NotoColorEmoji-LICENSE.txt",
                                modified: true,
                                rfnSafeNote: "Modified subset; renamed to RFN-safe family (XSTermEmoji). Does not use upstream Reserved Font Name.",
                                sourceFile: "tools/fonts/sources/NotoColorEmoji.ttf",
                                sourceSha256: "bf2a8506b80614ba190a34c7b037af1269a7d614fe9f3b613cc15cdeec6f814b"),
                        }),
                });
        }
    }

    /// <summary>Build/provenance information for the bundled font assets.</summary>
    public sealed class FontBuildInfo
    {
        /// <summary>Creates a new instance.</summary>
        public FontBuildInfo(string sourceDateEpoch, string tool, string fontToolsVersion, string script)
        {
            SourceDateEpoch = sourceDateEpoch;
            Tool = tool;
            FontToolsVersion = fontToolsVersion;
            Script = script;
        }

        /// <summary>SOURCE_DATE_EPOCH used for reproducible builds.</summary>
        public string SourceDateEpoch { get; }
        /// <summary>Tool used to build the font assets.</summary>
        public string Tool { get; }
        /// <summary>fontTools version used for the build.</summary>
        public string FontToolsVersion { get; }
        /// <summary>Build script path/name.</summary>
        public string Script { get; }
    }

    /// <summary>Metadata for a font pack (group of font files/ranges) bundled in the package.</summary>
    public sealed class FontPackInfo
    {
        /// <summary>Creates a new instance.</summary>
        public FontPackInfo(string name, bool primary, bool lazy, string status, IReadOnlyList<FontFileInfo> fonts)
        {
            Name = name;
            Primary = primary;
            Lazy = lazy;
            Status = status;
            Fonts = fonts;
        }

        /// <summary>Pack name (e.g. base, symbols, scripts, cjk, emoji).</summary>
        public string Name { get; }
        /// <summary>Whether this is the primary pack.</summary>
        public bool Primary { get; }
        /// <summary>Whether the pack is intended for lazy loading.</summary>
        public bool Lazy { get; }
        /// <summary>Pack status (e.g. bundled).</summary>
        public string Status { get; }
        /// <summary>Font files in this pack.</summary>
        public IReadOnlyList<FontFileInfo> Fonts { get; }
    }

    /// <summary>Metadata for a single bundled font asset.</summary>
    public sealed class FontFileInfo
    {
        /// <summary>Creates a new instance.</summary>
        public FontFileInfo(string file, string family, string source, string version, string sha256, string license, string licenseFile, bool modified, string rfnSafeNote, string sourceFile, string sourceSha256)
        {
            File = file;
            Family = family;
            Source = source;
            Version = version;
            Sha256 = sha256;
            License = license;
            LicenseFile = licenseFile;
            Modified = modified;
            RfnSafeNote = rfnSafeNote;
            SourceFile = sourceFile;
            SourceSha256 = sourceSha256;
        }

        /// <summary>Bundled asset file path (within the package).</summary>
        public string File { get; }
        /// <summary>Font family name.</summary>
        public string Family { get; }
        /// <summary>Upstream source URL or origin.</summary>
        public string Source { get; }
        /// <summary>Upstream/build version string.</summary>
        public string Version { get; }
        /// <summary>SHA-256 hash of the bundled file.</summary>
        public string Sha256 { get; }
        /// <summary>License identifier/text summary.</summary>
        public string License { get; }
        /// <summary>License file path within the package.</summary>
        public string LicenseFile { get; }
        /// <summary>Whether the bundled font was modified/subsetted from upstream.</summary>
        public bool Modified { get; }
        /// <summary>Reserved Font Name (RFN) safety note.</summary>
        public string RfnSafeNote { get; }
        /// <summary>Upstream source file name (empty if not applicable).</summary>
        public string SourceFile { get; }
        /// <summary>SHA-256 hash of the upstream source file (empty if not applicable).</summary>
        public string SourceSha256 { get; }
    }
}
