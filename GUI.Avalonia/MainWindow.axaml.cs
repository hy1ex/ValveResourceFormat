using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using GUI.Avalonia.Controls;
using GUI.Avalonia.Dialogs;
using GUI.Utils;

namespace GUI.Avalonia;

public partial class MainWindow : Window
{
    /// <summary>Width of the invisible band along the window edges that resizes it.</summary>
    private const double ResizeBorderThickness = 6;

    private static readonly Cursor ArrowCursor = new(StandardCursorType.Arrow);
    private static readonly Cursor TopLeftCursor = new(StandardCursorType.TopLeftCorner);
    private static readonly Cursor TopRightCursor = new(StandardCursorType.TopRightCorner);
    private static readonly Cursor BottomLeftCursor = new(StandardCursorType.BottomLeftCorner);
    private static readonly Cursor BottomRightCursor = new(StandardCursorType.BottomRightCorner);
    private static readonly Cursor LeftCursor = new(StandardCursorType.LeftSide);
    private static readonly Cursor RightCursor = new(StandardCursorType.RightSide);
    private static readonly Cursor TopCursor = new(StandardCursorType.TopSide);
    private static readonly Cursor BottomCursor = new(StandardCursorType.BottomSide);

    private ControlsBoxPanel.HoveredButton pressedButton;
    private WindowEdge? hoveredEdge;
    private bool resizing;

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

        MainLogo.PointerReleased += OnMainLogoPointerReleased;

        // The viewport captures the pointer, so the borders have to be hit before it sees the event
        AddHandler(PointerMovedEvent, OnWindowPointerMoved, RoutingStrategies.Tunnel);
        AddHandler(PointerPressedEvent, OnWindowPointerPressed, RoutingStrategies.Tunnel);
        AddHandler(PointerReleasedEvent, OnWindowPointerReleased, RoutingStrategies.Tunnel);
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

        var maximised = WindowState == WindowState.Maximized;

        ControlsBox.IsWindowMaximised = maximised;
        ControlsBox.InvalidateVisual();

        if (maximised)
        {
            // A maximised window does not have edges to resize
            hoveredEdge = null;
            Cursor = ArrowCursor;
        }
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

        // The menu and the logo act on their own clicks, dragging them would swallow those
        if (IsInside<Menu>(e.Source) || IsInside<Image>(e.Source))
        {
            return;
        }

        ControlsBox.CheckHoverState(e.GetPosition(ControlsBox));
        pressedButton = ControlsBox.CurrentHoveredButton;

        if (pressedButton != ControlsBoxPanel.HoveredButton.None)
        {
            return;
        }

        if (e.ClickCount == 2)
        {
            ToggleMaximised();
            return;
        }

        BeginMoveDrag(e);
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
                ToggleMaximised();
                break;
            case ControlsBoxPanel.HoveredButton.Discord:
                LaunchUri(AboutWindow.DiscordUrl);
                break;
        }
    }

    /// <summary>The WinForms logo opens the system menu, so this opens the same entries at the logo.</summary>
    private void OnMainLogoPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (e.InitialPressMouseButton != MouseButton.Left)
        {
            return;
        }

        CreateLogoMenu().ShowAt(MainLogo);
    }

    private MenuFlyout CreateLogoMenu()
    {
        var menu = new MenuFlyout();

        menu.Items.Add(CreateMenuItem("Minimize", () => WindowState = WindowState.Minimized));
        menu.Items.Add(CreateMenuItem(WindowState == WindowState.Maximized ? "Restore" : "Maximize", ToggleMaximised));
        menu.Items.Add(CreateMenuItem("Close", Close));

        menu.Items.Add(new Separator());

        menu.Items.Add(CreateMenuItem("Website", () => LaunchUri(AboutWindow.WebsiteUrl)));
        menu.Items.Add(CreateMenuItem("Settings", () => _ = OpenSettings()));
        menu.Items.Add(CreateMenuItem("About", () => _ = OpenAbout()));

        return menu;
    }

    private void OnWindowPointerMoved(object? sender, PointerEventArgs e)
    {
        if (resizing || WindowState == WindowState.Maximized)
        {
            return;
        }

        var edge = GetResizeEdge(e.GetPosition(this));

        if (edge == hoveredEdge)
        {
            return;
        }

        hoveredEdge = edge;
        Cursor = GetCursor(edge);
    }

    private void OnWindowPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (resizing || WindowState == WindowState.Maximized)
        {
            return;
        }

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            return;
        }

        if (GetResizeEdge(e.GetPosition(this)) is not { } edge)
        {
            return;
        }

        resizing = true;
        BeginResizeDrag(edge, e);
    }

    private void OnWindowPointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        resizing = false;
    }

    private async void OnFileOpenClick(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Source 2 model") { Patterns = ["*.vmdl_c"] },
                FilePickerFileTypes.All,
            ],
        }).ConfigureAwait(true);

        if (files.Count != 1 || files[0].TryGetLocalPath() is not { } path)
        {
            return;
        }

        AppInfo.LogInfo(nameof(MainWindow), $"Opening {path}");
        Viewport.LoadModel(path);
    }

    private async void OnSettingsClick(object? sender, RoutedEventArgs e) => await OpenSettings().ConfigureAwait(true);

    private async void OnAboutClick(object? sender, RoutedEventArgs e) => await OpenAbout().ConfigureAwait(true);

    private async Task OpenSettings()
    {
        var window = new SettingsWindow();
        await window.ShowDialog(this).ConfigureAwait(true);
    }

    private async Task OpenAbout()
    {
        var window = new AboutWindow();
        await window.ShowDialog(this).ConfigureAwait(true);
    }

    private void ToggleMaximised()
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void LaunchUri(string url)
    {
        _ = TopLevel.GetTopLevel(this)?.Launcher.LaunchUriAsync(new Uri(url));
    }

    private static MenuItem CreateMenuItem(string header, Action action)
    {
        var item = new MenuItem
        {
            Header = header,
        };

        item.Click += (_, _) => action();

        return item;
    }

    /// <summary>The edges of the window under <paramref name="position"/>, null away from them.</summary>
    private WindowEdge? GetResizeEdge(Point position)
    {
        var left = position.X <= ResizeBorderThickness;
        var right = position.X >= Bounds.Width - ResizeBorderThickness;
        var top = position.Y <= ResizeBorderThickness;
        var bottom = position.Y >= Bounds.Height - ResizeBorderThickness;

        return (left, right, top, bottom) switch
        {
            (true, _, true, _) => WindowEdge.NorthWest,
            (true, _, _, true) => WindowEdge.SouthWest,
            (_, true, true, _) => WindowEdge.NorthEast,
            (_, true, _, true) => WindowEdge.SouthEast,
            (true, _, _, _) => WindowEdge.West,
            (_, true, _, _) => WindowEdge.East,
            (_, _, true, _) => WindowEdge.North,
            (_, _, _, true) => WindowEdge.South,
            _ => null,
        };
    }

    private static Cursor GetCursor(WindowEdge? edge) => edge switch
    {
        WindowEdge.NorthWest => TopLeftCursor,
        WindowEdge.NorthEast => TopRightCursor,
        WindowEdge.SouthWest => BottomLeftCursor,
        WindowEdge.SouthEast => BottomRightCursor,
        WindowEdge.West => LeftCursor,
        WindowEdge.East => RightCursor,
        WindowEdge.North => TopCursor,
        WindowEdge.South => BottomCursor,
        _ => ArrowCursor,
    };

    private static bool IsInside<T>(object? source) where T : Visual
    {
        for (var visual = source as Visual; visual != null; visual = visual.GetVisualParent())
        {
            if (visual is T)
            {
                return true;
            }
        }

        return false;
    }
}
