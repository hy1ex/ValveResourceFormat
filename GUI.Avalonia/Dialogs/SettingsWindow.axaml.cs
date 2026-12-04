using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform;
using GUI.Avalonia.Theme;
using GUI.Utils;

namespace GUI.Avalonia.Dialogs;

/// <summary>
/// The settings this front end has, saved to the same file as the WinForms viewer.
/// </summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();

        ThemePicker.SelectedIndex = Math.Clamp(Settings.Config.Theme, 0, 2);
    }

    private void OnThemeChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (ThemePicker.SelectedIndex < 0)
        {
            return;
        }

        var theme = (AppTheme)ThemePicker.SelectedIndex;

        // Raised while the saved value is selected, and saving it again would rewrite the file
        if (Settings.Config.Theme == (int)theme)
        {
            return;
        }

        var systemPrefersDark = Application.Current?.PlatformSettings?.GetColorValues().ThemeVariant == PlatformThemeVariant.Dark;

        ThemeManager.Select(theme, systemPrefersDark);

        Settings.Config.Theme = (int)theme;
        Settings.Save();
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
