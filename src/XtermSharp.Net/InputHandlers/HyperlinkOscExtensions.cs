#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;

namespace XtermSharp.Net
{
	internal static class HyperlinkOscExtensions
	{
		public static void OscHyperlink(this Terminal terminal, string data)
		{
			// OSC 8 ; params ; uri
			if (string.IsNullOrEmpty(data)) { terminal.CurrentHyperlink = null; return; }
			var idx = data.IndexOf(';');
			string uri;
			if (idx < 0) uri = data;
			else uri = (idx + 1 < data.Length) ? data.Substring(idx + 1) : string.Empty;
			// trim trailing ST leftovers already stripped by parser.
			if (uri.Length > 2048) uri = uri.Substring(0, 2048);
			terminal.CurrentHyperlink = IsAllowedHyperlinkUri(uri) ? uri : null;
		}

		/// <summary>
		/// 0.2.32: defense-in-depth URI allowlist. Only absolute http/https hyperlinks are exposed.
		/// Rejects malformed/unsafe schemes (javascript:, data:, file:, etc.) and empty values.
		/// </summary>
		internal static bool IsAllowedHyperlinkUri(string uri)
		{
			if (string.IsNullOrEmpty(uri))
				return false;
			if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed))
				return false;
			return parsed.Scheme == Uri.UriSchemeHttps || parsed.Scheme == Uri.UriSchemeHttp;
		}
	}
}
