using System.Globalization;
using GUI.Avalonia.Platform;
using GUI.Types.Viewport;
using GUI.Utils;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// Picks the viewport path for the session: reparented window on X11, offscreen everywhere else.
/// </summary>
internal static class ViewportHostFactory
{
    /// <summary>
    /// Creates the host the session can use.
    /// </summary>
    /// <param name="windowHandle">The native handle of the Avalonia window, when it has one.</param>
    /// <param name="x">Left edge of the viewport inside the window.</param>
    /// <param name="y">Top edge of the viewport inside the window.</param>
    /// <param name="width">Initial width.</param>
    /// <param name="height">Initial height.</param>
    /// <param name="modelPath">Model to show, or null for the test model of this checkout.</param>
    /// <param name="failure">Why no host could be created.</param>
    /// <returns>The host, or null with <paramref name="failure"/> set.</returns>
    public static ViewportHost? Create(IntPtr windowHandle, int x, int y, int width, int height, string? modelPath, out string? failure)
    {
        failure = null;

        var model = LoadModel(modelPath);

        if (DisplayServerInfo.Current != DisplayServer.Wayland && windowHandle != IntPtr.Zero)
        {
            try
            {
                var direct = X11ViewportHost.TryCreate(windowHandle, model, x, y, width, height, out var directFailure);

                if (direct != null)
                {
                    return direct;
                }

                AppInfo.LogInfo(nameof(ViewportHostFactory), $"X11 viewport unavailable, rendering offscreen instead: {directFailure}");
            }
            catch (DllNotFoundException)
            {
                AppInfo.LogInfo(nameof(ViewportHostFactory), "libX11.so.6 is not installed, rendering offscreen instead.");
            }
            catch (EntryPointNotFoundException exception)
            {
                AppInfo.LogInfo(nameof(ViewportHostFactory), $"X11 viewport unavailable, rendering offscreen instead: {exception.Message}");
            }
        }

        // The context is disposed below on every path that does not hand it to the host
#pragma warning disable CA2000
        OpenGlContext? context;

        try
        {
            context = OpenGlContext.TryCreateOffscreen(width, height, out failure);
        }
        catch (DllNotFoundException)
        {
            failure = "libEGL.so.1 is not installed.";
            return null;
        }
        catch (EntryPointNotFoundException exception)
        {
            failure = exception.Message;
            return null;
        }

        if (context == null)
        {
            return null;
        }

        try
        {
            var host = new OffscreenViewportHost(context, model, width, height);
            context = null;
            return host;
        }
        catch (InvalidOperationException exception)
        {
            failure = exception.Message;
            return null;
        }
        finally
        {
            context?.Dispose();
        }
#pragma warning restore CA2000
    }

    private static PreviewGeometry? LoadModel(string? modelPath)
    {
        var path = modelPath ?? PreviewGeometry.FindDefaultModelPath();

        if (path == null)
        {
            AppInfo.LogInfo(nameof(ViewportHostFactory), "No model to show, drawing the stand-in mesh. Pass --model=<path> to load a .vmdl_c.");
            return null;
        }

        var model = PreviewGeometry.Load(path, out var failure);

        if (model == null)
        {
            AppInfo.LogInfo(nameof(ViewportHostFactory), $"Could not load '{path}', drawing the stand-in mesh instead: {failure}");
            return null;
        }

        var summary = string.Create(CultureInfo.InvariantCulture, $"Model '{model.Name}': {model.Indices.Length / 3} triangles in {model.Draws.Length} draw calls, radius {model.Radius}.");
        AppInfo.LogInfo(nameof(ViewportHostFactory), summary);
        return model;
    }
}
