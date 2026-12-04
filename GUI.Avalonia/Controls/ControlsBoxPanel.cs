using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using GUI.Avalonia.Theme;
using Vector = Avalonia.Vector;

namespace GUI.Avalonia.Controls;

/// <summary>
/// Discord, minimize, maximize and close buttons drawn at the right end of the title bar.
/// </summary>
/// <remarks>
/// A port of <c>GUI/Controls/ControlsBoxPanel.cs</c>; the numbers are in 96 DPI layout units, which is
/// what that control's DPI compensated values come out as. Hover state is fed in by the window, like the
/// WinForms version is fed by <c>WM_NCHITTEST</c>.
/// </remarks>
public sealed class ControlsBoxPanel : Control
{
    private const double ControlBoxIconSize = 10;
    private const double DiscordIconSize = 16;
    private const double TitleBarHeight = 35;
    private const double TitleBarButtonWidth = 45;

    public enum HoveredButton
    {
        None,
        Discord,
        Minimize,
        Maximize,
        Close,
    }

    public HoveredButton CurrentHoveredButton { get; private set; }

    public bool IsWindowMaximised { get; set; }

    private StreamGeometry? discordGlyph;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (this.TryFindResource("DiscordGlyph", out var resource))
        {
            discordGlyph = resource as StreamGeometry;
        }
    }

    public void CheckHoverState(Point point)
    {
        var buttonRects = GetButtonRects();
        var hovered = HoveredButton.None;

        if (buttonRects.Close.Contains(point))
        {
            hovered = HoveredButton.Close;
        }
        else if (buttonRects.Maximize.Contains(point))
        {
            hovered = HoveredButton.Maximize;
        }
        else if (buttonRects.Minimize.Contains(point))
        {
            hovered = HoveredButton.Minimize;
        }
        else if (buttonRects.Discord.Contains(point))
        {
            hovered = HoveredButton.Discord;
        }

        if (hovered == CurrentHoveredButton)
        {
            return;
        }

        CurrentHoveredButton = hovered;
        InvalidateVisual();
    }

    public void ClearHoverState()
    {
        if (CurrentHoveredButton == HoveredButton.None)
        {
            return;
        }

        CurrentHoveredButton = HoveredButton.None;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        var palette = ThemeManager.Palette;
        var iconPen = new Pen(new SolidColorBrush(palette.Contrast), 1);
        var buttonRects = GetButtonRects();

        if (CurrentHoveredButton != HoveredButton.None)
        {
            var hoverColor = CurrentHoveredButton == HoveredButton.Close
                ? palette.ControlBoxHighlightCloseButton
                : palette.ControlBoxHighlight;

            context.FillRectangle(new SolidColorBrush(hoverColor), GetButtonRect(CurrentHoveredButton, buttonRects));
        }

        DrawDiscord(context, buttonRects.Discord);

        var minimizeIcon = CenterIcon(buttonRects.Minimize);
        var minimizeLineY = Math.Floor(buttonRects.Minimize.Y + (buttonRects.Minimize.Height / 2));

        context.DrawLine(iconPen,
            new Point(minimizeIcon.X, minimizeLineY),
            new Point(minimizeIcon.X + minimizeIcon.Width, minimizeLineY));

        var maximizeIcon = CenterIcon(buttonRects.Maximize);

        if (IsWindowMaximised)
        {
            const double Offset = 2;
            var restoreIcon = new Rect(
                maximizeIcon.X,
                maximizeIcon.Y + Offset,
                maximizeIcon.Width - Offset,
                maximizeIcon.Height - Offset);

            context.DrawLine(iconPen, restoreIcon.BottomLeft, restoreIcon.BottomRight);
            context.DrawLine(iconPen, restoreIcon.TopLeft, restoreIcon.TopRight);
            context.DrawLine(iconPen, restoreIcon.TopRight, restoreIcon.BottomRight);
            // One pixel above, which is where the WinForms version hides a gap in the corner
            context.DrawLine(iconPen, new Point(restoreIcon.X, restoreIcon.Top - 1), restoreIcon.BottomLeft);

            context.DrawLine(iconPen, new Point(maximizeIcon.X + Offset, maximizeIcon.Top), maximizeIcon.TopRight);
            context.DrawLine(iconPen, maximizeIcon.TopRight, new Point(maximizeIcon.Right, maximizeIcon.Bottom - Offset));
        }
        else
        {
            context.DrawLine(iconPen, maximizeIcon.BottomLeft, maximizeIcon.BottomRight);
            context.DrawLine(iconPen, maximizeIcon.TopLeft, maximizeIcon.TopRight);
            context.DrawLine(iconPen, maximizeIcon.TopRight, maximizeIcon.BottomRight);
            context.DrawLine(iconPen, new Point(maximizeIcon.X, maximizeIcon.Top - 1), maximizeIcon.BottomLeft);
        }

        var closeIcon = CenterIcon(buttonRects.Close);
        // Always white so the X contrasts with the red hover fill
        var closePen = CurrentHoveredButton == HoveredButton.Close
            ? new Pen(new SolidColorBrush(Colors.White), 1)
            : iconPen;

        context.DrawLine(closePen, closeIcon.TopLeft, closeIcon.BottomRight);
        context.DrawLine(closePen, closeIcon.BottomLeft, closeIcon.TopRight);
    }

    private void DrawDiscord(DrawingContext context, Rect buttonRect)
    {
        if (discordGlyph == null)
        {
            return;
        }

        var scale = DiscordIconSize / 24.0;
        var x = Math.Floor(buttonRect.X + ((buttonRect.Width - DiscordIconSize) / 2));
        var y = Math.Floor(buttonRect.Y + ((buttonRect.Height - DiscordIconSize) / 2));

        using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(x, y)))
        {
            context.DrawGeometry(Brushes.White, null, discordGlyph);
        }
    }

    private static Rect CenterIcon(Rect buttonRect)
    {
        var x = Math.Floor(buttonRect.X + ((buttonRect.Width - ControlBoxIconSize) / 2));
        var y = Math.Floor(buttonRect.Y + ((buttonRect.Height - ControlBoxIconSize) / 2));

        return new Rect(x, y, ControlBoxIconSize, ControlBoxIconSize);
    }

    private static Rect GetButtonRect(HoveredButton button, ButtonRects buttonRects) => button switch
    {
        HoveredButton.Close => buttonRects.Close,
        HoveredButton.Maximize => buttonRects.Maximize,
        HoveredButton.Minimize => buttonRects.Minimize,
        HoveredButton.Discord => buttonRects.Discord,
        _ => default,
    };

    private ButtonRects GetButtonRects()
    {
        var close = new Rect(Bounds.Width - TitleBarButtonWidth, 0, TitleBarButtonWidth, TitleBarHeight);
        var maximize = close.Translate(new Vector(-TitleBarButtonWidth, 0));
        var minimize = maximize.Translate(new Vector(-TitleBarButtonWidth, 0));
        var discord = minimize.Translate(new Vector(-TitleBarButtonWidth, 0));

        return new ButtonRects(close, maximize, minimize, discord);
    }

    private readonly record struct ButtonRects(Rect Close, Rect Maximize, Rect Minimize, Rect Discord);
}
