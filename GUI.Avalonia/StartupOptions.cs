using GUI.Avalonia.Platform;
using GUI.Avalonia.Rendering;

namespace GUI.Avalonia;

/// <summary>
/// Switches that pick the display server, the graphics backend and the shown model.
/// </summary>
sealed record StartupOptions(GraphicsBackend Backend, DisplayServer DisplayServer, string? ModelPath = null)
{
    public static StartupOptions Parse(string[] args)
    {
        var options = new StartupOptions(GraphicsBackend.OpenGl, DisplayServer.Auto);

        foreach (var arg in args)
        {
            if (arg.StartsWith("--model=", StringComparison.Ordinal))
            {
                options = options with { ModelPath = arg["--model=".Length..] };
                continue;
            }

            options = arg switch
            {
                "--renderer=opengl" => options with { Backend = GraphicsBackend.OpenGl },
                "--renderer=vulkan" => options with { Backend = GraphicsBackend.Vulkan },
                "--wayland" => options with { DisplayServer = DisplayServer.Wayland },
                "--x11" => options with { DisplayServer = DisplayServer.X11 },
                _ => options,
            };
        }

        return options;
    }
}
