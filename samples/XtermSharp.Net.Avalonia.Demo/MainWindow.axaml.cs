using Avalonia.Controls;
using Avalonia.Markup.Xaml;
using XtermSharp.Net;
using XtermSharp.Net.Avalonia.Bridge;

namespace XtermSharp.Net.Avalonia.Demo;

/// <summary>
/// Sample window: attaches an in-process echo transport to the control's own
/// bridge. A real host replaces <see cref="DemoEchoTransport"/> with an adapter
/// over its SSH channel or PTY.
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly DemoEchoTransport _transport = new();

    /// <summary>Loads the XAML and wires the transport.</summary>
    public MainWindow()
    {
        AvaloniaXamlLoader.Load(this);
        Closed += (_, _) => _transport.Stop();

        // Declared in XAML, so the control created its own bridge: attach here.
        Terminal.Bridge.Attach(_transport);
        _transport.Start();
    }
}
