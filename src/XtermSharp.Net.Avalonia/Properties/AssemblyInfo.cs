using Avalonia.Metadata;

// XAML wiring. The control is mapped into Avalonia's default XML namespace, so a
// consuming view needs no extra xmlns declaration (<TerminalControl/> works out
// of the box). A dedicated namespace is also mapped with the "xterm" prefix for
// hosts that prefer explicit prefixes and for XAML designer completion.
[assembly: XmlnsDefinition("https://github.com/avaloniaui", "XtermSharp.Net.Avalonia.Controls")]
[assembly: XmlnsDefinition("https://github.com/sokol-44/XtermSharp.Net", "XtermSharp.Net.Avalonia.Controls")]
[assembly: XmlnsPrefix("https://github.com/sokol-44/XtermSharp.Net", "xterm")]
