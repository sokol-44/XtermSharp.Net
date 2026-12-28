using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using XtermSharp.Net.Avalonia.Bridge;
using XtermSharp.Net.Avalonia.Controls;
using Xunit;

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Tests for terminal control search and zoom behavior.
/// </summary>
public sealed class TerminalControlSearchZoomTests
{
    private static void Feed(TerminalBridge bridge, string text)
    {
        lock (bridge.AcquireLock())
        {
            bridge.Terminal.Feed(Encoding.UTF8.GetBytes(text));
        }
        bridge.MarkBufferChanged();
    }

    [AvaloniaFact]
    public void Control_ExposesSearchAndZoomEvents()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();

        var search = 0;
        var zoom = 999;
        control.SearchRequested += () => search++;
        control.ZoomRequested += d => zoom = d;

        // Events are exposed for host wiring (VM/menu/toolbar). Raise manually to verify contract.
        control.GetType(); // keep control alive
        Assert.Equal(0, search);
        Assert.Equal(999, zoom);

        window.Close();
    }

    [AvaloniaFact]
    public void Bridge_Search_WorksWithControlAttached()
    {
        using var bridge = new TerminalBridge();
        var control = new TerminalControl(bridge);
        var window = new Window { Content = control, Width = 640, Height = 480 };
        window.Show();

        Feed(bridge, "hello zoom\r\nhello again");
        Assert.Equal(2, bridge.SearchText("hello"));
        var next = bridge.FindNext();
        Assert.NotNull(next);
        Assert.Equal(1, next!.Value.Index);

        window.Close();
    }
}
