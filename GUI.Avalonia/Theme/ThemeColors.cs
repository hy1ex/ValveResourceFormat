using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;

namespace GUI.Avalonia.Theme;

/// <summary>
/// The viewer's palette, the values are the same as <c>GUI.Utils.Themer</c> so both front ends match.
/// </summary>
sealed class ThemeColors
{
    /// <summary>For background elements like the window itself and titlebars.</summary>
    public required Color App { get; init; }
    /// <summary>For elements which need to stand out from the background.</summary>
    public required Color AppMiddle { get; init; }
    /// <summary>For elements which need to sit between <see cref="AppMiddle"/> and the foreground.</summary>
    public required Color AppSoft { get; init; }

    /// <summary>For borders meant to visually separate parts of the interface.</summary>
    public required Color Border { get; init; }

    /// <summary>For any element which needs contrast from the background, like text.</summary>
    public required Color Contrast { get; init; }
    /// <summary>For any element which needs contrast but does not have to be as visible.</summary>
    public required Color ContrastSoft { get; init; }

    /// <summary>For the hover state of the control box buttons except close.</summary>
    public required Color ControlBoxHighlight { get; init; }
    /// <summary>For the hover state of the close button.</summary>
    public required Color ControlBoxHighlightCloseButton { get; init; }

    /// <summary>For anything that needs to be accented like hovering over a tab.</summary>
    public required Color HoverAccent { get; init; }
    /// <summary>For anything that needs to be accented.</summary>
    public required Color Accent { get; init; }
    /// <summary>Background for items that must draw attention. Text on it is white.</summary>
    public required Color Attention { get; init; }

    public static ThemeColors Dark { get; } = new()
    {
        App = Color.FromRgb(22, 25, 32),
        AppMiddle = Color.FromRgb(34, 39, 51),
        AppSoft = Color.FromRgb(44, 49, 61),

        Border = Color.FromRgb(51, 57, 74),

        Contrast = Color.FromRgb(255, 255, 255),
        ContrastSoft = Color.FromRgb(158, 159, 164),

        ControlBoxHighlight = Color.FromRgb(67, 67, 67),
        ControlBoxHighlightCloseButton = Color.FromRgb(240, 20, 20),

        HoverAccent = Color.FromRgb(0, 66, 151),
        Accent = Color.FromRgb(99, 161, 255),
        Attention = Color.FromRgb(214, 55, 55),
    };

    public static ThemeColors Light { get; } = new()
    {
        App = Color.FromRgb(218, 218, 218),
        AppMiddle = Color.FromRgb(236, 236, 236),
        AppSoft = Color.FromRgb(251, 251, 251),

        Border = Color.FromRgb(188, 188, 188),

        Contrast = Color.FromRgb(0, 0, 0),
        ContrastSoft = Color.FromRgb(80, 80, 80),

        ControlBoxHighlight = Color.FromRgb(170, 170, 170),
        ControlBoxHighlightCloseButton = Color.FromRgb(240, 20, 20),

        HoverAccent = Color.FromRgb(140, 191, 255),
        Accent = Color.FromRgb(99, 161, 255),
        Attention = Color.FromRgb(200, 40, 40),
    };
}

/// <summary>
/// The theme the user picked, the values match the settings file written by the WinForms viewer.
/// </summary>
enum AppTheme
{
    System = 0,
    Light = 1,
    Dark = 2,
}

/// <summary>
/// Chooses the palette and publishes it as application resources.
/// </summary>
static class ThemeManager
{
    public static ThemeColors Palette { get; private set; } = ThemeColors.Light;

    public static AppTheme Current { get; private set; } = AppTheme.Light;

    public static void Initialize(int configuredTheme, bool systemPrefersDark) => Select((AppTheme)configuredTheme, systemPrefersDark);

    /// <summary>Switches to <paramref name="theme"/>, resolving <see cref="AppTheme.System"/> with the desktop preference.</summary>
    public static void Select(AppTheme theme, bool systemPrefersDark)
    {
        if (theme == AppTheme.System || !Enum.IsDefined(theme))
        {
            theme = systemPrefersDark ? AppTheme.Dark : AppTheme.Light;
        }

        Current = theme;
        Palette = theme == AppTheme.Dark ? ThemeColors.Dark : ThemeColors.Light;

        Apply(Application.Current!);
    }

    private static void Apply(Application application)
    {
        var resources = application.Resources;

        resources["AppBackgroundBrush"] = new SolidColorBrush(Palette.App);
        resources["AppMiddleBrush"] = new SolidColorBrush(Palette.AppMiddle);
        resources["AppSoftBrush"] = new SolidColorBrush(Palette.AppSoft);
        resources["AppBorderBrush"] = new SolidColorBrush(Palette.Border);
        resources["AppContrastBrush"] = new SolidColorBrush(Palette.Contrast);
        resources["AppContrastSoftBrush"] = new SolidColorBrush(Palette.ContrastSoft);
        resources["AppAccentBrush"] = new SolidColorBrush(Palette.Accent);
        resources["AppHoverAccentBrush"] = new SolidColorBrush(Palette.HoverAccent);
        resources["AppAttentionBrush"] = new SolidColorBrush(Palette.Attention);
        resources["AppControlBoxHighlightBrush"] = new SolidColorBrush(Palette.ControlBoxHighlight);
        resources["AppControlBoxHighlightCloseBrush"] = new SolidColorBrush(Palette.ControlBoxHighlightCloseButton);

        application.RequestedThemeVariant = Current == AppTheme.Dark ? ThemeVariant.Dark : ThemeVariant.Light;
    }
}
