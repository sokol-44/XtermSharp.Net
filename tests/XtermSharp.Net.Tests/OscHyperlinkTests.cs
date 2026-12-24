using XtermSharp.Net;
using Xunit;

namespace XtermSharp.Net.Tests;

/// <summary>
/// OSC 8 hyperlink handling (0.2.32 hardening: scheme allowlist).
/// </summary>
public class OscHyperlinkTests
{
    [Theory]
    [InlineData("https://example.com/path?q=1")]
    [InlineData("http://example.com")]
    public void Osc8_AllowsHttpHttps(string uri)
    {
        var h = new TerminalHarness();
        h.Feed($"\x1b]8;;{uri}\x07");
        Assert.Equal(uri, h.Terminal.CurrentHyperlink);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,hi")]
    [InlineData("file:///etc/passwd")]
    [InlineData("ftp://example.com/file")]
    [InlineData("not a uri")]
    public void Osc8_RejectsUnsafeOrInvalidUri(string uri)
    {
        var h = new TerminalHarness();
        h.Feed($"\x1b]8;;{uri}\x07");
        Assert.Null(h.Terminal.CurrentHyperlink);
    }

    [Fact]
    public void Osc8_EmptyUri_ClearsHyperlink()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b]8;;https://example.com\x07");
        Assert.Equal("https://example.com", h.Terminal.CurrentHyperlink);
        h.Feed("\x1b]8;;\x07");
        Assert.Null(h.Terminal.CurrentHyperlink);
    }

    [Fact]
    public void Osc8_MalformedPayload_ClearsHyperlink()
    {
        var h = new TerminalHarness();
        h.Feed("\x1b]8;;https://example.com\x07");
        h.Feed("\x1b]8\x07");
        Assert.Null(h.Terminal.CurrentHyperlink);
    }
}
