using GUI.Types.Viewport;
using WriteableBitmap = global::Avalonia.Media.Imaging.WriteableBitmap;

namespace GUI.Avalonia.Rendering.Viewport;

/// <summary>
/// Something the viewport renders into: an offscreen buffer for Wayland, or a reparented native
/// window for X11.
/// </summary>
internal abstract class ViewportHost : IDisposable
{
    /// <summary>Initializes a new instance of the <see cref="ViewportHost"/> class.</summary>
    /// <param name="model">Geometry to draw, or null to draw the stand-in mesh.</param>
    protected ViewportHost(PreviewGeometry? model)
    {
        Scene = new ViewportScene(model);
    }

    /// <summary>Gets the scene the host draws.</summary>
    protected ViewportScene Scene { get; }

    /// <summary>
    /// Gets whether the host draws straight into a native window, in which case the UI has no pixels
    /// to show.
    /// </summary>
    public abstract bool IsDirect { get; }

    /// <summary>Gets a short description of the path in use, for the log.</summary>
    public abstract string Description { get; }

    /// <summary>Gets the last frame drawn, or null for a direct host.</summary>
    public WriteableBitmap? Frame { get; protected set; }

    /// <summary>Places the viewport at a position inside the window, in logical pixels.</summary>
    /// <param name="x">Left edge.</param>
    /// <param name="y">Top edge.</param>
    /// <param name="width">Width.</param>
    /// <param name="height">Height.</param>
    public abstract void SetBounds(int x, int y, int width, int height);

    /// <summary>Draws one frame.</summary>
    /// <param name="seconds">Seconds since the viewport started.</param>
    /// <returns>The frame to show, or null when the host presented it itself.</returns>
    public abstract WriteableBitmap? Render(double seconds);

    /// <summary>Turns the camera around the scene.</summary>
    /// <param name="deltaX">Horizontal drag in pixels.</param>
    /// <param name="deltaY">Vertical drag in pixels.</param>
    public void Orbit(float deltaX, float deltaY) => Scene.Orbit(deltaX, deltaY);

    /// <summary>Zooms the camera.</summary>
    /// <param name="delta">Wheel delta.</param>
    public void Zoom(float delta) => Scene.Zoom(delta);

    /// <inheritdoc/>
    public abstract void Dispose();
}
