using GUI.Types.Viewport;
using WriteableBitmap = global::Avalonia.Media.Imaging.WriteableBitmap;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// Renders into a native child window reparented under the viewer's X11 window, the way the WinForms
/// build does, so frames are swapped straight to the screen with no readback.
/// </summary>
internal sealed class X11ViewportHost : ViewportHost
{
    private readonly IntPtr x11Display;
    private readonly OpenGlContext context;
    private IntPtr window;
    private int width;
    private int height;

    private X11ViewportHost(IntPtr x11Display, IntPtr window, OpenGlContext context, PreviewGeometry? model, int width, int height)
        : base(model)
    {
        this.x11Display = x11Display;
        this.window = window;
        this.context = context;
        this.width = width;
        this.height = height;

        context.MakeCurrent();
        Scene.Initialize();
    }

    /// <inheritdoc/>
    public override bool IsDirect => true;

    /// <inheritdoc/>
    public override string Description => $"X11 reparented window, OpenGL {context.Version}";

    /// <summary>
    /// Creates the child window under <paramref name="parentWindow"/> and opens a context on it.
    /// </summary>
    /// <param name="parentWindow">The X11 window of the Avalonia toplevel.</param>
    /// <param name="x">Left edge inside the parent.</param>
    /// <param name="y">Top edge inside the parent.</param>
    /// <param name="width">Initial width.</param>
    /// <param name="height">Initial height.</param>
    /// <param name="failure">Why the host could not be created.</param>
    /// <returns>The host, or null with <paramref name="failure"/> set.</returns>
    public static X11ViewportHost? TryCreate(IntPtr parentWindow, PreviewGeometry? model, int x, int y, int width, int height, out string? failure)
    {
        var display = X11.XOpenDisplay(null);

        if (display == IntPtr.Zero)
        {
            failure = "XOpenDisplay failed, so there is no X11 connection to reparent a window into.";
            return null;
        }

        var window = X11.XCreateSimpleWindow(display, parentWindow, x, y, (uint)width, (uint)height, 0, 0, 0);

        if (window == IntPtr.Zero)
        {
            X11.XCloseDisplay(display);
            failure = "XCreateSimpleWindow failed.";
            return null;
        }

        X11.XReparentWindow(display, window, parentWindow, x, y);
        X11.XMapRaised(display, window);
        X11.XSync(display, discard: 0);

        var context = OpenGlContext.TryCreateX11(display, window, out failure);

        if (context == null)
        {
            X11.XDestroyWindow(display, window);
            X11.XCloseDisplay(display);
            return null;
        }

        return new X11ViewportHost(display, window, context, model, Math.Max(1, width), Math.Max(1, height));
    }

    /// <inheritdoc/>
    public override void SetBounds(int x, int y, int width, int height)
    {
        this.width = Math.Max(1, width);
        this.height = Math.Max(1, height);

        X11.XMoveResizeWindow(x11Display, window, x, y, (uint)this.width, (uint)this.height);
        X11.XFlush(x11Display);
    }

    /// <inheritdoc/>
    public override WriteableBitmap? Render(double seconds)
    {
        context.MakeCurrent();
        Scene.Render(width, height, seconds);
        context.SwapBuffers();

        return null;
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        context.MakeCurrent();
        Scene.Dispose();
        context.Dispose();

        if (window != IntPtr.Zero)
        {
            X11.XDestroyWindow(x11Display, window);
            X11.XCloseDisplay(x11Display);
            window = IntPtr.Zero;
        }
    }
}
