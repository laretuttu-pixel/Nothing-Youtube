using Microsoft.Web.WebView2.Core;
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Shell;
using System.Windows.Interop;

namespace NothingYouTube;

public partial class MainWindow : Window
{
    private const uint MonitorDefaultToNearest = 2;
    private const uint SwpNoOwnerZOrder = 0x0200;
    private const uint SwpFrameChanged = 0x0020;
    private const uint SwpShowWindow = 0x0040;
    private static readonly IntPtr HwndTop = IntPtr.Zero;

    private bool _isFullscreen;
    private bool _f11Down;
    private bool _savedTopmost;
    private WindowState _savedWindowState;
    private Rect _savedWindowBounds;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfo
    {
        public int Size;
        public NativeRect Monitor;
        public NativeRect Work;
        public uint Flags;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    public MainWindow()
    {
        InitializeComponent();
        ApplyWindowChrome(fullscreen: false);

        Loaded += async (_, _) =>
        {
            try
            {
                await Browser.EnsureCoreWebView2Async();
                Browser.CoreWebView2.Settings.AreDefaultContextMenusEnabled = true;
                Browser.CoreWebView2.Settings.IsStatusBarEnabled = false;
                Browser.CoreWebView2.Settings.AreDevToolsEnabled = false;
                Browser.CoreWebView2.NavigationCompleted += (_, _) => LoadingPanel.Visibility = Visibility.Collapsed;
                Browser.AcceleratorKeyPressed += Browser_AcceleratorKeyPressed;
                Browser.Source = new Uri("https://www.youtube.com/");
            }
            catch (Exception ex)
            {
                LoadingPanel.Visibility = Visibility.Visible;
                MessageBox.Show("Не удалось запустить встроенный YouTube. Проверь подключение к интернету и наличие Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                    "Nothing YouTube", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        };
    }

    private void Browser_AcceleratorKeyPressed(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
    {
        // WebView2 имеет собственное окно, поэтому перехватываем F11 и когда фокус внутри YouTube.
        if (e.VirtualKey != 0x7A) return; // VK_F11

        if (e.KeyEventKind == CoreWebView2KeyEventKind.KeyDown ||
            e.KeyEventKind == CoreWebView2KeyEventKind.SystemKeyDown)
        {
            e.Handled = true;
            if (!_f11Down)
            {
                _f11Down = true;
                Dispatcher.BeginInvoke(new Action(ToggleFullscreen));
            }
        }
        else if (e.KeyEventKind == CoreWebView2KeyEventKind.KeyUp ||
                 e.KeyEventKind == CoreWebView2KeyEventKind.SystemKeyUp)
        {
            _f11Down = false;
            e.Handled = true;
        }
    }

    private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.F11)
        {
            e.Handled = true;
            if (!_f11Down)
            {
                _f11Down = true;
                ToggleFullscreen();
            }
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        if (e.Key == Key.F11) _f11Down = false;
    }

    private void ToggleFullscreen()
    {
        if (_isFullscreen) ExitFullscreen();
        else EnterFullscreen();
    }

    private void EnterFullscreen()
    {
        if (_isFullscreen) return;

        _savedWindowState = WindowState;
        _savedWindowBounds = WindowState == WindowState.Maximized
            ? RestoreBounds
            : new Rect(Left, Top, Width, Height);
        _savedTopmost = Topmost;

        // Скрываем интерфейс приложения: YouTube занимает весь экран, включая область панели задач.
        _isFullscreen = true;
        AppHeader.Visibility = Visibility.Collapsed;
        HeaderRow.Height = new GridLength(0);
        SideBar.Visibility = Visibility.Collapsed;
        SidebarColumn.Width = new GridLength(0);
        ApplyWindowChrome(fullscreen: true);

        WindowState = WindowState.Normal;
        ResizeMode = ResizeMode.NoResize;
        // Подождать применения нового стиля окна, затем растянуть HWND до границ монитора.
        Dispatcher.BeginInvoke(new Action(() =>
        {
            ApplyFullMonitorBounds();
            Browser.Focus();
        }));
    }

    private void ApplyWindowChrome(bool fullscreen)
    {
        // Создаём новый WindowChrome для каждого режима, не меняя Freezable,
        // который WPF мог уже заморозить после подключения к окну.
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = fullscreen ? 0 : 58,
            ResizeBorderThickness = fullscreen ? new Thickness(0) : new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
    }

    private void ApplyFullMonitorBounds()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        var monitor = MonitorFromWindow(hwnd, MonitorDefaultToNearest);
        var info = new MonitorInfo { Size = Marshal.SizeOf<MonitorInfo>() };

        if (monitor != IntPtr.Zero && GetMonitorInfo(monitor, ref info))
        {
            var bounds = info.Monitor; // В отличие от Work, Monitor включает и область панели задач.
            SetWindowPos(hwnd, HwndTop,
                bounds.Left, bounds.Top,
                bounds.Right - bounds.Left,
                bounds.Bottom - bounds.Top,
                SwpNoOwnerZOrder | SwpFrameChanged | SwpShowWindow);
        }
        else
        {
            // Резервный вариант для необычной конфигурации дисплеев.
            Left = 0;
            Top = 0;
            Width = SystemParameters.PrimaryScreenWidth;
            Height = SystemParameters.PrimaryScreenHeight;
        }
    }

    private void ExitFullscreen()
    {
        if (!_isFullscreen) return;
        _isFullscreen = false;

        Topmost = _savedTopmost;
        AppHeader.Visibility = Visibility.Visible;
        HeaderRow.Height = new GridLength(58);
        SideBar.Visibility = Visibility.Visible;
        SidebarColumn.Width = new GridLength(205);
        ApplyWindowChrome(fullscreen: false);

        ResizeMode = ResizeMode.CanResize;
        WindowState = WindowState.Normal;
        Left = _savedWindowBounds.Left;
        Top = _savedWindowBounds.Top;
        Width = Math.Max(900, _savedWindowBounds.Width);
        Height = Math.Max(600, _savedWindowBounds.Height);
        if (_savedWindowState == WindowState.Maximized)
            WindowState = WindowState.Maximized;
        Activate();
        Browser.Focus();
    }

    private void MinimizeWindow_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void ToggleMaximize_Click(object sender, RoutedEventArgs e)
    {
        if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
        else WindowState = WindowState.Maximized;
    }

    private void MainWindow_StateChanged(object? sender, EventArgs e)
    {
        if (MaximizeButton is not null)
        {
            MaximizeButton.Content = WindowState == WindowState.Maximized ? "❐" : "□";
            MaximizeButton.ToolTip = WindowState == WindowState.Maximized ? "Восстановить" : "Развернуть";
        }
    }

    private void CloseWindow_Click(object sender, RoutedEventArgs e) => Close();

    private void Nav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string url && Browser.CoreWebView2 is not null)
            Browser.CoreWebView2.Navigate(url);
    }

    private void Search_Click(object sender, RoutedEventArgs e) => Search();
    private void SearchBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            Search();
            e.Handled = true;
        }
    }

    private void Search()
    {
        var q = SearchBox.Text.Trim();
        if (q.Length > 0 && Browser.CoreWebView2 is not null)
            Browser.CoreWebView2.Navigate("https://www.youtube.com/results?search_query=" + Uri.EscapeDataString(q));
    }

    private void Refresh_Click(object sender, RoutedEventArgs e) => Browser.CoreWebView2?.Reload();
    private void Back_Click(object sender, RoutedEventArgs e)
    {
        if (Browser.CoreWebView2?.CanGoBack == true) Browser.CoreWebView2.GoBack();
    }
    private void Forward_Click(object sender, RoutedEventArgs e)
    {
        if (Browser.CoreWebView2?.CanGoForward == true) Browser.CoreWebView2.GoForward();
    }
}
