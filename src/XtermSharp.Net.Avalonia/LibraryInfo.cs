using System;
using System.Reflection;
using System.Text;

namespace XtermSharp.Net.Avalonia
{
    /// <summary>
    /// Package metadata and version information for <c>XtermSharp.Net.Avalonia</c>.
    /// </summary>
    public sealed class LibraryInfo
    {
        private static readonly Lazy<LibraryInfo> Current = new Lazy<LibraryInfo>(Build);

        private LibraryInfo(string packageId, string version, string informationalVersion, string gitCommitShort, string assemblyVersion, string url, string repositoryUrl, string license, string description, string authors, string copyright, string frameworkDescription)
        {
            PackageId = packageId;
            Version = version;
            InformationalVersion = informationalVersion;
            GitCommitShort = gitCommitShort;
            AssemblyVersion = assemblyVersion;
            Url = url;
            RepositoryUrl = repositoryUrl;
            License = license;
            Description = description;
            Authors = authors;
            Copyright = copyright;
            FrameworkDescription = frameworkDescription;
        }

        /// <summary>NuGet package identifier.</summary>
        public string PackageId { get; }
        /// <summary>Package version (MinVer/assembly informational version).</summary>
        public string Version { get; }
        /// <summary>Full informational version (may include commit height/hash).</summary>
        public string InformationalVersion { get; }
        /// <summary>Short git commit hash (8 characters) when available; otherwise empty.</summary>
        public string GitCommitShort { get; }
        /// <summary>Assembly version.</summary>
        public string AssemblyVersion { get; }
        /// <summary>Package/project URL.</summary>
        public string Url { get; }
        /// <summary>Source repository URL.</summary>
        public string RepositoryUrl { get; }
        /// <summary>SPDX license identifier.</summary>
        public string License { get; }
        /// <summary>Package description.</summary>
        public string Description { get; }
        /// <summary>Package authors.</summary>
        public string Authors { get; }
        /// <summary>Copyright notice.</summary>
        public string Copyright { get; }
        /// <summary>Runtime framework description.</summary>
        public string FrameworkDescription { get; }

        /// <summary>Gets package metadata for this library.</summary>
        public static LibraryInfo Get() => Current.Value;

        /// <summary>Returns this metadata as a JSON string.</summary>
        public string ToJson(bool indented = false)
        {
            var sb = new StringBuilder();
            var nl = indented ? "\n" : string.Empty;
            var sp = indented ? "  " : string.Empty;
            sb.Append('{').Append(nl);
            AppendString(sb, sp, "packageId", PackageId, true, nl);
            AppendString(sb, sp, "version", Version, true, nl);
            AppendString(sb, sp, "informationalVersion", InformationalVersion, true, nl);
            AppendString(sb, sp, "gitCommitShort", GitCommitShort, true, nl);
            AppendString(sb, sp, "assemblyVersion", AssemblyVersion, true, nl);
            AppendString(sb, sp, "url", Url, true, nl);
            AppendString(sb, sp, "repositoryUrl", RepositoryUrl, true, nl);
            AppendString(sb, sp, "license", License, true, nl);
            AppendString(sb, sp, "description", Description, true, nl);
            AppendString(sb, sp, "authors", Authors, true, nl);
            AppendString(sb, sp, "copyright", Copyright, true, nl);
            AppendString(sb, sp, "frameworkDescription", FrameworkDescription, false, nl);
            sb.Append(indented ? "\n}" : "}");
            return sb.ToString();
        }

        /// <inheritdoc />
        public override string ToString() => ToJson(indented: false);

        private static LibraryInfo Build()
        {
            var asm = typeof(LibraryInfo).Assembly;
            var informational = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? string.Empty;
            var version = informational.Length > 0 ? informational : (asm.GetName().Version?.ToString() ?? string.Empty);
            var assemblyVersion = asm.GetName().Version?.ToString() ?? string.Empty;
            var company = asm.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? string.Empty;
            var copyright = asm.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty;
            var description = asm.GetCustomAttribute<AssemblyDescriptionAttribute>()?.Description ?? string.Empty;
            return new LibraryInfo(
                packageId: "XtermSharp.Net.Avalonia",
                version: version,
                informationalVersion: informational,
                gitCommitShort: GetGitCommitShort(asm, informational),
                assemblyVersion: assemblyVersion,
                url: "https://github.com/sokol-44/XtermSharp.Net",
                repositoryUrl: "https://github.com/sokol-44/XtermSharp.Net",
                license: "MIT",
                description: description.Length > 0 ? description : "Avalonia terminal emulator control (SkiaSharp renderer, keyboard/pointer input, font catalog) powered by XtermSharp.Net.",
                authors: company.Length > 0 ? company : "Michał Sokołowski;Miguel de Icaza",
                copyright: copyright,
                frameworkDescription: System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription);
        }

        private static string GetGitCommitShort(Assembly asm, string informationalVersion)
        {
            foreach (var meta in asm.GetCustomAttributes<AssemblyMetadataAttribute>())
            {
                if ((string.Equals(meta.Key, "SourceRevisionId", StringComparison.Ordinal) ||
                     string.Equals(meta.Key, "RepositoryCommit", StringComparison.Ordinal)) &&
                    !string.IsNullOrEmpty(meta.Value))
                {
                    return NormalizeShortHash(meta.Value!);
                }
            }

            var plus = informationalVersion.IndexOf('+');
            if (plus >= 0 && plus + 1 < informationalVersion.Length)
            {
                var buildMeta = informationalVersion.Substring(plus + 1);
                var parts = buildMeta.Split('.');
                for (int i = parts.Length - 1; i >= 0; i--)
                {
                    var p = parts[i];
                    if (p.Length > 0 && p[0] == 'g') p = p.Substring(1);
                    if (p.Length >= 7 && IsHexLike(p))
                        return NormalizeShortHash(p);
                }

                return NormalizeShortHash(buildMeta.Replace(".", string.Empty));
            }

            return string.Empty;
        }

        private static string NormalizeShortHash(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var trimmed = value.Trim();
            if (trimmed.Length > 8) trimmed = trimmed.Substring(0, 8);
            return trimmed;
        }

        private static bool IsHexLike(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < value.Length; i++)
            {
                var c = value[i];
                bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
                if (!hex) return false;
            }
            return true;
        }

        /// <summary>
        /// Appends a JSON string property to a <see cref="StringBuilder"/>.
        /// </summary>
        /// <param name="sb">The target builder.</param>
        /// <param name="sp">The indentation/prefix string.</param>
        /// <param name="name">The JSON property name.</param>
        /// <param name="value">The property value.</param>
        /// <param name="comma">Whether to append a trailing comma.</param>
        /// <param name="nl">The newline string.</param>
        internal static void AppendString(StringBuilder sb, string sp, string name, string value, bool comma, string nl)
        {
            sb.Append(sp).Append('"').Append(name).Append("\":\"").Append(Escape(value)).Append('"');
            if (comma) sb.Append(',');
            sb.Append(nl);
        }

        /// <summary>
        /// Escapes a string for JSON output.
        /// </summary>
        /// <param name="value">The value to escape.</param>
        /// <returns>The escaped string.</returns>
        internal static string Escape(string value)
        {
            if (string.IsNullOrEmpty(value)) return string.Empty;
            var sb = new StringBuilder(value.Length);
            foreach (var c in value)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (char.IsControl(c))
                            sb.Append("\\u").Append(((int)c).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                        else
                            sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }
    }
}
