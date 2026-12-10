using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;

// Wires every test in this assembly to the headless Avalonia application below.
// Required once per test assembly by Avalonia.Headless.XUnit.
[assembly: AvaloniaTestApplication(typeof(XtermSharp.Net.Avalonia.Tests.TestAppBuilder))]

namespace XtermSharp.Net.Avalonia.Tests;

/// <summary>
/// Minimal headless application for the control tests. A theme is mandatory even
/// headlessly (controls need style-provided templates to measure/render); styles
/// are added in code so the test project needs no XAML.
/// </summary>
public sealed class TestApp : Application
{
    /// <summary>Applies the Fluent theme required by headless controls.</summary>
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
    }
}

/// <summary>
/// Entry point referenced by <c>[AvaloniaTestApplication]</c>; the headless session
/// calls <see cref="BuildAvaloniaApp"/> to construct the application.
/// </summary>
public static class TestAppBuilder
{
    /// <summary>
    /// Builds the app with the headless platform (no real windowing).
    /// <c>UseSkia()</c> plus <c>UseHeadlessDrawing = false</c> enable real Skia
    /// rendering, which <c>CaptureRenderedFrame</c> and the pixel assertions need.
    /// </summary>
    /// <returns>Configured builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApp>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions
        {
            UseHeadlessDrawing = false
        });
}
