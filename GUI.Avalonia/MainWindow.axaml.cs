using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using GUI.Avalonia.Controls;
using GUI.Utils;

namespace GUI.Avalonia;

public partial class MainWindow : Window
{
    private const string DiscordUrl = "https://discord.gg/s9QQ7Wg7r4";

    private ControlsBoxPanel.HoveredButton pressedButton;

    public MainWindow() : this(StartupOptions.Parse([]))
    {
    }

    internal MainWindow(StartupOptions options)
    {
        InitializeComponent();

        Viewport.PreviewModelPath = options.ModelPath;

        PropertyChanged += OnWindowPropertyChanged;

        TitleStrip.PointerMoved += OnTitleStripPointerMoved;
        TitleStrip.PointerExited += OnTitleStripPointerExited;
        TitleStrip.PointerPressed += OnTitleStripPointerPressed;
        TitleStrip.PointerReleased += OnTitleStripPointerReleased;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);

        // Which windowing backend actually came up, Wayland or the X11 fallback
        AppInfo.LogInfo(nameof(MainWindow), $"Window backend: {TryGetPlatformHandle()?.HandleDescriptor ?? "unknown"}");
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != WindowStateProperty)
        {
            return;
        }

        ControlsBox.IsWindowMaximised = WindowState == WindowState.Maximized;
        ControlsBox.InvalidateVisual();
    }

    private void OnTitleStripPointerMoved(object? sender, PointerEventArgs e)
    {
        ControlsBox.CheckHoverState(e.GetPosition(ControlsBox));
    }

    private void OnTitleStripPointerExited(object? sender, PointerEventArgs e)
    {
        ControlsBox.ClearHoverState();
    }

    private void OnTitleStripPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        ControlsBox.CheckHoverState(e.GetPosition(ControlsBox));
        pressedButton = ControlsBox.CurrentHoveredButton;
    }

    private void OnTitleStripPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        var button = pressedButton;
        pressedButton = ControlsBoxPanel.HoveredButton.None;

        if (button == ControlsBoxPanel.HoveredButton.None || button != ControlsBox.CurrentHoveredButton)
        {
            return;
        }

        switch (button)
        {
            case ControlsBoxPanel.HoveredButton.Close:
                Close();
                break;
            case ControlsBoxPanel.HoveredButton.Minimize:
                WindowState = WindowState.Minimized;
                break;
            case ControlsBoxPanel.HoveredButton.Maximize:
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                break;
            case ControlsBoxPanel.HoveredButton.Discord:
                _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(DiscordUrl));
                break;
        }
    }
}
