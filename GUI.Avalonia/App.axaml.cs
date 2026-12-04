using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using GUI.Avalonia.Theme;
using GUI.Utils;

namespace GUI.Avalonia;

public partial class App : Application
{
    /// <summary>Gets or sets the parsed command line switches of this session.</summary>
    internal static StartupOptions Options { get; set; } = StartupOptions.Parse([]);

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var systemPrefersDark = PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark;

            ThemeManager.Initialize(Settings.Config.Theme, systemPrefersDark);

            desktop.MainWindow = new MainWindow(Options);
        }

        base.OnFrameworkInitializationCompleted();
    }
}
