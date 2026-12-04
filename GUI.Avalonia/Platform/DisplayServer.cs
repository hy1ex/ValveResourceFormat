namespace GUI.Avalonia.Platform;

/// <summary>
/// The display server a session runs on.
/// </summary>
enum DisplayServer
{
    /// <summary>Pick from the session environment.</summary>
    Auto,
    Wayland,
    X11,
}

/// <summary>
/// Detects the session's display server, which decides how a viewport can be shown.
/// </summary>
static class DisplayServerInfo
{
    private static DisplayServer? forced;

    public static DisplayServer Current => forced ?? Detect();

    public static bool IsWayland => Current == DisplayServer.Wayland;

    public static void Force(DisplayServer displayServer)
    {
        forced = displayServer;
    }

    private static DisplayServer Detect()
    {
        var sessionType = Environment.GetEnvironmentVariable("XDG_SESSION_TYPE");

        if (string.Equals(sessionType, "wayland", StringComparison.OrdinalIgnoreCase))
        {
            return DisplayServer.Wayland;
        }

        if (string.Equals(sessionType, "x11", StringComparison.OrdinalIgnoreCase))
        {
            return DisplayServer.X11;
        }

        // Wayland first: an X11 session has no WAYLAND_DISPLAY, a Wayland session usually has both
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("WAYLAND_DISPLAY")))
        {
            return DisplayServer.Wayland;
        }

        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("DISPLAY")))
        {
            return DisplayServer.X11;
        }

        return DisplayServer.Auto;
    }
}
