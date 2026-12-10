using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace XtermSharp.Net.Avalonia.Demo;

/// <summary>Application object: loads the XAML theme and opens the sample window.</summary>
public sealed class App : Application
{
    /// <summary>Loads the compiled XAML (theme, styles).</summary>
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <summary>Creates the main window once the desktop lifetime is ready.</summary>
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
