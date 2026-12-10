using Avalonia;

namespace XtermSharp.Net.Avalonia.Demo;

/// <summary>Entry point: desktop lifetime with automatic platform detection.</summary>
internal static class Program
{
    /// <summary>Starts the sample application.</summary>
    /// <param name="args">Command-line arguments (unused).</param>
    [STAThread]
    public static void Main(string[] args) =>
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>
    /// Builds the Avalonia application. Public and side-effect free so design-time
    /// tooling (and tests) can reuse the same configuration.
    /// </summary>
    /// <returns>Configured builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UsePlatformDetect().LogToTrace();
}
