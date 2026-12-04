using System.IO;
using System.Reflection;
using Avalonia;
using GUI.Avalonia.Platform;
using GUI.Avalonia.Rendering;
using GUI.Utils;

namespace GUI.Avalonia;

static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        var options = StartupOptions.Parse(args);
        App.Options = options;

        LoadVersion();

        AppInfo.LogError = static (component, message) => Console.Error.WriteLine($"{component}: {message}");
        AppInfo.LogInfo = static (component, message) => Console.WriteLine($"{component}: {message}");

        Settings.Load();

        if (options.DisplayServer != DisplayServer.Auto)
        {
            DisplayServerInfo.Force(options.DisplayServer);
        }

        GraphicsBackendSetup.Apply(options.Backend);

        AppInfo.LogInfo(nameof(Program), $"Display server: {DisplayServerInfo.Current}, renderer: {options.Backend}");

        // The lifetime would read the startup switches as its own, so hand it none of them
        BuildAvaloniaApp().StartWithClassicDesktopLifetime([]);
    }

    private static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

        if (OperatingSystem.IsLinux() && DisplayServerInfo.Current != DisplayServer.X11)
        {
            // Picks Wayland when a compositor is reachable, X11 otherwise
            builder = builder.UseWaylandWithFallback();
        }

        return builder;
    }

    private static void LoadVersion()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        if (string.IsNullOrEmpty(informationalVersion))
        {
            throw new InvalidDataException("Failed to find version number");
        }

        AppInfo.ProductVersion = informationalVersion;
        AppInfo.Channel = Settings.UpdateChannel.Dev;
    }
}
