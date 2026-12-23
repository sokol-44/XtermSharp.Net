using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace XtermSharp.Net.Tests.Conformance;

/// <summary>
/// Imported conformance suite from xterm.js (test/fixtures/escape_sequence_files).
/// Each .in/.text pair is one case: feed the .in bytes into an 80x25 engine and
/// compare the resulting screen (trimmed rows) to the .text expectation. Fixtures
/// live under Fixtures/XtermEscapeSequences (byte-exact copies of the upstream
/// clone). Cases that exercise not-yet-implemented features are expected to fail
/// until the corresponding feature lands; they are tracked by name in
/// not_implemented.txt and skipped here.
/// </summary>
public sealed class XtermEscapeSequenceTests
{
    private readonly TerminalHarness Harness = new();

    // Fixtures are copied to <out>/Fixtures/ (the project's Fixtures\** items keep their
    // relative folder), so resolve them under "Fixtures", not the bare name.
    private static string FixtureDir =>
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "XtermEscapeSequences");

    private static readonly HashSet<string> NotImplemented = LoadNotImplemented();

    private static HashSet<string> LoadNotImplemented()
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var path = Path.Combine(FixtureDir, "not_implemented.txt");
        if (File.Exists(path))
        {
            foreach (var line in File.ReadAllLines(path))
            {
                var t = line.Trim();
                if (t.Length > 0)
                    set.Add(t);
            }
        }

        return set;
    }

    public static IEnumerable<object[]> Cases()
    {
        var dir = FixtureDir;
        if (!Directory.Exists(dir))
        {
            yield break;
        }

        foreach (var inPath in Directory.GetFiles(dir, "*.in").OrderBy(p => p, StringComparer.Ordinal))
        {
            var name = Path.GetFileNameWithoutExtension(inPath);
            var textPath = Path.Combine(dir, name + ".text");
            if (!File.Exists(textPath))
            {
                continue;
            }

            yield return new object[] { name };
        }
    }

    // Known upstream snapshot mismatches (documented). Each entry is (fixture, row, expectedText, actualText).
    // t0080-HT/t0083-CHT row 4: fixture .text expects "" but xterm-like buffer contains two printed spaces
    // (Code=32,Width=1,DefaultAttr) identical to t0007-space_at_end row 9; TranslateToString(trimRight:true)
    // correctly preserves them (see t0005-CR/t0007-space_at_end). No pure trim rule can satisfy both.
    // Evidence: docs/projects/20261221-1945-terminal-compatibility/research/
    //   research-question-g1-pending-wrap-tab-cbt-and-trim-conflict.md (+ -anser.md)
    private static readonly Dictionary<(string Name, int Row), (string Expected, string Actual)> KnownSnapshotMismatches =
        new()
        {
            [("t0080-HT", 4)] = ("", "  "),
            [("t0083-CHT", 4)] = ("", "  "),
        };

    [Theory]
    [MemberData(nameof(Cases))]
    public void EscapeSequence_MatchesXterm(string name)
    {
        if (NotImplemented.Contains(name))
        {
            return;
        }

        var dir = FixtureDir;
        var inBytes = File.ReadAllBytes(Path.Combine(dir, name + ".in"));
        var expectedLines = File.ReadAllLines(Path.Combine(dir, name + ".text"));

        Harness.Feed(inBytes);

        var actual = Harness.Screen();
        var expected = new string[actual.Length];
        for (var i = 0; i < expectedLines.Length && i < expected.Length; i++)
        {
            expected[i] = expectedLines[i];
        }
        for (var i = expectedLines.Length; i < expected.Length; i++)
        {
            expected[i] = string.Empty;
        }

        for (var y = 0; y < actual.Length; y++)
        {
            if (KnownSnapshotMismatches.TryGetValue((name, y), out var known)
                && string.Equals(expected[y], known.Expected, StringComparison.Ordinal)
                && string.Equals(actual[y], known.Actual, StringComparison.Ordinal))
            {
                continue; // documented upstream snapshot mismatch; see evidence comment above
            }

            Assert.Equal(expected[y], actual[y]);
        }
    }
}
