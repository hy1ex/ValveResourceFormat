using Avalonia.Controls;
using Avalonia.Interactivity;
using GUI.Utils;

namespace GUI.Avalonia.Dialogs;

/// <summary>
/// The windows the WinForms viewer opens from its About entry, with the same links.
/// </summary>
public partial class AboutWindow : Window
{
    public const string WebsiteUrl = "https://s2v.app/";
    public const string DiscordUrl = "https://discord.gg/s9QQ7Wg7r4";
    public const string IssuesUrl = "https://github.com/ValveResourceFormat/ValveResourceFormat/issues";

    public AboutWindow()
    {
        InitializeComponent();

        VersionText.Text = AppInfo.ProductVersion;
    }

    private void OnWebsiteClick(object? sender, RoutedEventArgs e) => Launch(WebsiteUrl);

    private void OnDiscordClick(object? sender, RoutedEventArgs e) => Launch(DiscordUrl);

    private void OnIssuesClick(object? sender, RoutedEventArgs e) => Launch(IssuesUrl);

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void Launch(string url) => _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(url));
}
