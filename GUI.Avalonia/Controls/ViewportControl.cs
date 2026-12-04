using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using GUI.Avalonia.Rendering.Viewport;
using GUI.Utils;

namespace GUI.Avalonia.Controls;

/// <summary>
/// The 3D viewport: renders the scene through a <see cref="ViewportHost"/> and forwards camera input
/// to it.
/// </summary>
public class ViewportControl : Control
{
    private readonly Stopwatch clock = new();

    private ViewportHost? host;
    private DispatcherTimer? timer;
    private string? failure;
    private bool startAttempted;
    private bool dragging;
    private Point lastPointerPosition;

    /// <summary>Gets or sets the model to show, or null for the test model of this checkout.</summary>
    public string? PreviewModelPath { get; set; }

    /// <summary>Replaces the shown model, rebuilding the host so the new geometry is uploaded.</summary>
    public void LoadModel(string path)
    {
        PreviewModelPath = path;

        Shutdown();
        TryStart();
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        clock.Start();

        // The window handle and the final layout are only there once this subtree is attached
        Dispatcher.UIThread.Post(TryStart, DispatcherPriority.Background);
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        Shutdown();
    }

    /// <inheritdoc/>
    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);

        if (host == null)
        {
            TryStart();
            return;
        }

        UpdateHostBounds();
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        if (failure != null)
        {
            var text = new FormattedText(
                $"3D viewport unavailable: {failure}",
                CultureInfo.InvariantCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                13,
                Brushes.Gray);

            context.DrawText(text, new Point(16, 16));
            return;
        }

        if (host?.Frame is not { } frame)
        {
            return;
        }

        // OpenGL hands back the bottom row first
        using (context.PushTransform(Matrix.CreateScale(1, -1) * Matrix.CreateTranslation(0, Bounds.Height)))
        {
            context.DrawImage(frame, new Rect(0, 0, Bounds.Width, Bounds.Height));
        }
    }

    /// <inheritdoc/>
    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var point = e.GetCurrentPoint(this);

        if (!point.Properties.IsLeftButtonPressed)
        {
            return;
        }

        lastPointerPosition = point.Position;
        dragging = true;
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);

        if (!dragging || host == null)
        {
            return;
        }

        var position = e.GetPosition(this);
        host.Orbit((float)(position.X - lastPointerPosition.X), (float)(position.Y - lastPointerPosition.Y));
        lastPointerPosition = position;
        e.Handled = true;
    }

    /// <inheritdoc/>
    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);

        dragging = false;
        e.Pointer.Capture(null);
    }

    /// <inheritdoc/>
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        host?.Zoom((float)e.Delta.Y);
        e.Handled = true;
    }

    private void TryStart()
    {
        if (host != null || startAttempted)
        {
            return;
        }

        if (Bounds.Width < 2 || Bounds.Height < 2)
        {
            return;
        }

        startAttempted = true;

        var topLevel = TopLevel.GetTopLevel(this);
        Point origin = topLevel is null ? default : this.TranslatePoint(default, topLevel) ?? default;

        host = ViewportHostFactory.Create(
            topLevel?.TryGetPlatformHandle()?.Handle ?? IntPtr.Zero,
            (int)origin.X,
            (int)origin.Y,
            Math.Max(1, (int)Bounds.Width),
            Math.Max(1, (int)Bounds.Height),
            PreviewModelPath,
            out failure);

        if (host == null)
        {
            AppInfo.LogInfo(nameof(ViewportControl), $"3D viewport unavailable: {failure}");
            InvalidateVisual();
            return;
        }

        AppInfo.LogInfo(nameof(ViewportControl), $"Viewport: {host.Description}");

        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        timer.Tick += OnTick;
        timer.Start();
    }

    private void UpdateHostBounds()
    {
        if (host == null)
        {
            return;
        }

        var topLevel = TopLevel.GetTopLevel(this);
        Point origin = topLevel is null ? default : this.TranslatePoint(default, topLevel) ?? default;

        host.SetBounds(
            (int)origin.X,
            (int)origin.Y,
            Math.Max(1, (int)Bounds.Width),
            Math.Max(1, (int)Bounds.Height));
    }

    private void OnTick(object? sender, EventArgs e)
    {
        if (host == null)
        {
            return;
        }

        try
        {
            host.Render(clock.Elapsed.TotalSeconds);

            if (!host.IsDirect)
            {
                InvalidateVisual();
            }
        }
        catch (InvalidOperationException exception)
        {
            AppInfo.LogError(nameof(ViewportControl), exception.ToString());
            Shutdown();
            failure = exception.Message;
            InvalidateVisual();
        }
    }

    private void Shutdown()
    {
        if (timer != null)
        {
            timer.Stop();
            timer.Tick -= OnTick;
            timer = null;
        }

        host?.Dispose();
        host = null;
        startAttempted = false;
    }
}
