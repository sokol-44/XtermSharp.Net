#nullable disable // Vendored XtermSharp body: pre-nullable upstream code (see CONTRIBUTING.md).
using System;
using System.Globalization;

namespace XtermSharp.Net
{
	internal static class ShellIntegrationOscExtensions
	{
		/// <summary>
		/// Hostile-stream guard: semantic markers are tiny; anything huge is not
		/// a real shell-integration payload and is dropped without parsing.
		/// </summary>
		const int MaxPayloadLength = 4096;

		/// <summary>
		/// OSC 133 ; &lt;kind&gt; [; params] - semantic prompt/command markers
		/// (FinalTerm / shell integration protocol).
		/// A = prompt start, B = command start, C = output start,
		/// D [; exit-code] = command end, P = prompt kind (informational only).
		/// </summary>
		public static void OscShellIntegration(this Terminal terminal, string data)
		{
			if (string.IsNullOrEmpty(data) || data.Length > MaxPayloadLength)
				return;

			var idx = data.IndexOf(';');
			var kind = idx < 0 ? data : data.Substring(0, idx);
			var rest = idx < 0 ? string.Empty : data.Substring(idx + 1);

			switch (kind)
			{
				case "A":
					terminal.MarkShellIntegration(ShellIntegrationMarker.PromptStart);
					break;
				case "B":
					terminal.MarkShellIntegration(ShellIntegrationMarker.CommandStart);
					break;
				case "C":
					terminal.MarkShellIntegration(ShellIntegrationMarker.OutputStart);
					break;
				case "D":
					// D [; exit-code] [; other params]
					var exitCode = -1;
					var semi = rest.IndexOf(';');
					var codeText = semi < 0 ? rest : rest.Substring(0, semi);
					if (codeText.Length > 0 &&
						int.TryParse(codeText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var code))
						exitCode = code;
					terminal.MarkShellIntegration(ShellIntegrationMarker.CommandEnd, exitCode);
					break;
				case "P":
					// Prompt kind (e.g. "P;k=s" for secondary prompt): informational only.
					break;
				default:
					// Unknown marker kind: ignore.
					break;
			}
		}
	}
}
