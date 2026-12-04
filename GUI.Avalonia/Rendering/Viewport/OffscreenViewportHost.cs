using Avalonia;
using Avalonia.Media.Imaging;
using GUI.Types.Viewport;
using Avalonia.Platform;
using OpenTK.Graphics.OpenGL;
using GlPixelFormat = OpenTK.Graphics.OpenGL.PixelFormat;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// Renders the scene into an offscreen buffer and hands the pixels to the UI, which is the only
/// presentation Wayland allows since it never gives the application a native window handle.
/// </summary>
internal sealed class OffscreenViewportHost : ViewportHost
{
    private readonly OpenGlContext context;
    private int width;
    private int height;

    public OffscreenViewportHost(OpenGlContext context, PreviewGeometry? model, int width, int height)
        : base(model)
    {
        this.context = context;
        this.width = Math.Max(1, width);
        this.height = Math.Max(1, height);

        context.MakeCurrent();
        Scene.Initialize();

        Frame = CreateFrame(this.width, this.height);
    }

    /// <inheritdoc/>
    public override bool IsDirect => false;

    /// <inheritdoc/>
    public override string Description => $"offscreen, OpenGL {context.Version}";

    /// <inheritdoc/>
    public override void SetBounds(int x, int y, int width, int height)
    {
        var newWidth = Math.Max(1, width);
        var newHeight = Math.Max(1, height);

        if (newWidth == this.width && newHeight == this.height)
        {
            return;
        }

        this.width = newWidth;
        this.height = newHeight;

        context.MakeCurrent();
        context.ResizeOffscreen(newWidth, newHeight);
        Frame = CreateFrame(newWidth, newHeight);
    }

    /// <inheritdoc/>
    public override WriteableBitmap? Render(double seconds)
    {
        if (Frame is null)
        {
            return null;
        }

        context.MakeCurrent();

        GL.BindFramebuffer(FramebufferTarget.Framebuffer, 0);
        Scene.Render(width, height, seconds);

        // The buffer is BGRA with the top row first, so the rows have to be flipped when drawn
        using var buffer = Frame.Lock();
        GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
        GL.ReadPixels(0, 0, width, height, GlPixelFormat.Bgra, PixelType.UnsignedByte, buffer.Address);

        return Frame;
    }

    /// <inheritdoc/>
    public override void Dispose()
    {
        context.MakeCurrent();
        Scene.Dispose();
        context.Dispose();
    }

    private static WriteableBitmap CreateFrame(int width, int height)
        => new(new PixelSize(width, height), new global::Avalonia.Vector(96, 96), global::Avalonia.Platform.PixelFormat.Bgra8888, AlphaFormat.Opaque);
}
