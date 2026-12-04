using System.Runtime.InteropServices;
using System.Threading;
using OpenTK;
using OpenTK.Graphics.OpenGL;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// An OpenGL 4.6 core context owned by the viewport, on a pbuffer or on an X11 child window.
/// </summary>
internal sealed class OpenGlContext : IDisposable
{
    private static readonly Lock BindingsLock = new();
    private static bool bindingsLoaded;

    private readonly IntPtr display;
    private readonly IntPtr config;
    private readonly IntPtr? x11Window;
    private IntPtr surface;
    private IntPtr context;
    private bool disposed;

    private OpenGlContext(IntPtr display, IntPtr config, IntPtr surface, IntPtr context, IntPtr? x11Window)
    {
        this.display = display;
        this.config = config;
        this.surface = surface;
        this.context = context;
        this.x11Window = x11Window;
    }

    /// <summary>Gets the GL version string the context came up with, once it is current.</summary>
    public string Version { get; private set; } = "unknown";

    /// <summary>
    /// Opens an offscreen context with no window attached, which is what Wayland needs.
    /// </summary>
    /// <param name="width">Initial pbuffer width.</param>
    /// <param name="height">Initial pbuffer height.</param>
    /// <param name="failure">Why the context could not be opened.</param>
    /// <returns>The context, or null with <paramref name="failure"/> set.</returns>
    public static OpenGlContext? TryCreateOffscreen(int width, int height, out string? failure)
    {
        var display = OpenDisplay(IntPtr.Zero, surfaceless: true, out failure);

        if (display == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            if (!TrySelectConfig(display, out var config, includeWindowBit: false, out failure))
            {
                Egl.Terminate(display);
                return null;
            }

            Egl.BindApi(Egl.OpenGlApi);

            var attributes = new[]
            {
                Egl.Width, width,
                Egl.Height, height,
                Egl.None,
            };

            var surface = Egl.CreatePbufferSurface(display, config, attributes);

            if (surface == IntPtr.Zero)
            {
                Egl.Terminate(display);
                failure = $"eglCreatePbufferSurface failed with 0x{Egl.GetError():X4}.";
                return null;
            }

            var instance = Create(display, config, surface, x11Window: null, out failure);

            if (instance == null)
            {
                Egl.DestroySurface(display, surface);
                Egl.Terminate(display);
            }

            return instance;
        }
        catch (DllNotFoundException)
        {
            Egl.Terminate(display);
            failure = "libEGL.so.1 is not installed.";
            return null;
        }
    }

    /// <summary>
    /// Opens a context on an existing X11 window, so frames can be swapped straight into it.
    /// </summary>
    /// <param name="x11Display">The Xlib display connection.</param>
    /// <param name="x11Window">The X11 window to render into.</param>
    /// <param name="failure">Why the context could not be opened.</param>
    /// <returns>The context, or null with <paramref name="failure"/> set.</returns>
    public static OpenGlContext? TryCreateX11(IntPtr x11Display, IntPtr x11Window, out string? failure)
    {
        var display = OpenDisplay(x11Display, surfaceless: false, out failure);

        if (display == IntPtr.Zero)
        {
            return null;
        }

        if (!TrySelectConfig(display, out var config, includeWindowBit: true, out failure))
        {
            Egl.Terminate(display);
            return null;
        }

        Egl.BindApi(Egl.OpenGlApi);

        var surface = Egl.CreateWindowSurface(display, config, x11Window, [Egl.None]);

        if (surface == IntPtr.Zero)
        {
            Egl.Terminate(display);
            failure = $"eglCreateWindowSurface failed with 0x{Egl.GetError():X4}.";
            return null;
        }

        var instance = Create(display, config, surface, x11Window, out failure);

        if (instance == null)
        {
            Egl.DestroySurface(display, surface);
            Egl.Terminate(display);
        }

        return instance;
    }

    /// <summary>Makes the context current on the calling thread and loads the GL bindings once.</summary>
    public void MakeCurrent()
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (Egl.MakeCurrent(display, surface, surface, context) != Egl.Success)
        {
            throw new InvalidOperationException($"eglMakeCurrent failed with 0x{Egl.GetError():X4}.");
        }

        lock (BindingsLock)
        {
            if (!bindingsLoaded)
            {
                GL.LoadBindings(new EglBindingsContext());
                bindingsLoaded = true;
            }
        }

        Version = GL.GetString(StringName.Version) ?? "unknown";
    }

    /// <summary>Replaces the pbuffer with one of the new size, keeping every GL object alive.</summary>
    /// <param name="width">New width.</param>
    /// <param name="height">New height.</param>
    public void ResizeOffscreen(int width, int height)
    {
        ObjectDisposedException.ThrowIf(disposed, this);

        if (x11Window != null)
        {
            throw new InvalidOperationException("Only the offscreen context has a pbuffer to resize.");
        }

        var newSurface = Egl.CreatePbufferSurface(display, config, new[] { Egl.Width, width, Egl.Height, height, Egl.None });

        if (newSurface == IntPtr.Zero)
        {
            throw new InvalidOperationException($"eglCreatePbufferSurface failed with 0x{Egl.GetError():X4}.");
        }

        if (Egl.MakeCurrent(display, newSurface, newSurface, context) != Egl.Success)
        {
            var error = Egl.GetError();
            Egl.DestroySurface(display, newSurface);
            throw new InvalidOperationException($"eglMakeCurrent on the resized pbuffer failed with 0x{error:X4}.");
        }

        Egl.DestroySurface(display, surface);
        surface = newSurface;
    }

    /// <summary>Presents the back buffer of a window surface.</summary>
    public void SwapBuffers()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        Egl.SwapBuffers(display, surface);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        if (disposed)
        {
            return;
        }

        disposed = true;

        _ = Egl.MakeCurrent(display, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        Egl.DestroySurface(display, surface);
        Egl.DestroyContext(display, context);
        Egl.Terminate(display);

        surface = IntPtr.Zero;
        context = IntPtr.Zero;
    }

    private static OpenGlContext? Create(IntPtr display, IntPtr config, IntPtr surface, IntPtr? x11Window, out string? failure)
    {
        var attributes = new[]
        {
            Egl.ContextMajorVersion, 4,
            Egl.ContextMinorVersion, 6,
            Egl.ContextOpenGlProfileMask, Egl.ContextOpenGlCoreProfileBit,
            Egl.None,
        };

        var context = Egl.CreateContext(display, config, IntPtr.Zero, attributes);

        if (context == IntPtr.Zero)
        {
            failure = $"eglCreateContext failed with 0x{Egl.GetError():X4}.";
            return null;
        }

        var instance = new OpenGlContext(display, config, surface, context, x11Window);

        try
        {
            instance.MakeCurrent();
        }
        catch (InvalidOperationException exception)
        {
            instance.Dispose();
            failure = exception.Message;
            return null;
        }

        failure = null;
        return instance;
    }

    private static IntPtr OpenDisplay(IntPtr nativeDisplay, bool surfaceless, out string? failure)
    {
        failure = null;
        IntPtr display;

        try
        {
            display = GetPlatformDisplay(nativeDisplay, surfaceless);

            if (display == IntPtr.Zero)
            {
                failure = "eglGetDisplay returned no display.";
                return IntPtr.Zero;
            }

            if (Egl.Initialize(display, out _, out _) != Egl.Success)
            {
                failure = $"eglInitialize failed with 0x{Egl.GetError():X4}.";
                return IntPtr.Zero;
            }

            return display;
        }
        catch (DllNotFoundException)
        {
            failure = "libEGL.so.1 is not installed.";
            return IntPtr.Zero;
        }
        catch (EntryPointNotFoundException exception)
        {
            failure = exception.Message;
            return IntPtr.Zero;
        }
    }

    private static IntPtr GetPlatformDisplay(IntPtr nativeDisplay, bool surfaceless)
    {
        try
        {
            var display = surfaceless
                ? Egl.GetPlatformDisplay(Egl.PlatformSurfacelessMesa, IntPtr.Zero, IntPtr.Zero)
                : Egl.GetPlatformDisplay(Egl.PlatformX11Khr, nativeDisplay, IntPtr.Zero);

            if (display != IntPtr.Zero)
            {
                return display;
            }
        }
        catch (EntryPointNotFoundException)
        {
            // EGL 1.4 libraries do not export the platform extension entry point
        }

        return Egl.GetDisplay(nativeDisplay);
    }

    private static bool TrySelectConfig(IntPtr display, out IntPtr config, bool includeWindowBit, out string? failure)
    {
        var attributes = new List<int>
        {
            Egl.SurfaceType, includeWindowBit ? Egl.WindowBit | Egl.PbufferBit : Egl.PbufferBit,
            Egl.RenderableType, Egl.OpenGlBit,
            Egl.RedSize, 8,
            Egl.GreenSize, 8,
            Egl.BlueSize, 8,
            Egl.AlphaSize, 8,
            Egl.DepthSize, 24,
            Egl.None,
        };

        if (Egl.ChooseConfig(display, attributes.ToArray(), out config, 1, out var count) != Egl.Success || count == 0)
        {
            failure = $"eglChooseConfig found no config (0x{Egl.GetError():X4}).";
            return false;
        }

        failure = null;
        return true;
    }
}

/// <summary>
/// Resolves GL entry points through EGL, falling back to the GL library for the core functions EGL
/// does not hand out.
/// </summary>
internal sealed class EglBindingsContext : IBindingsContext
{
    private static readonly IntPtr GlLibrary = LoadGlLibrary();

    /// <inheritdoc/>
    public IntPtr GetProcAddress(string procName)
    {
        var address = Egl.GetProcAddress(procName);

        if (address == IntPtr.Zero && GlLibrary != IntPtr.Zero)
        {
            NativeLibrary.TryGetExport(GlLibrary, procName, out address);
        }

        return address;
    }

    private static IntPtr LoadGlLibrary()
    {
        foreach (var name in (string[])["libGL.so.1", "libGL.so"])
        {
            if (NativeLibrary.TryLoad(name, out var handle))
            {
                return handle;
            }
        }

        return IntPtr.Zero;
    }
}
