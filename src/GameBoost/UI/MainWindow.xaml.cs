using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using GameBoost.Core.Interop;
using GameBoost.UI.ViewModels;

namespace GameBoost.UI;

public partial class MainWindow : Window
{
    private const int WmSetIcon = 0x0080;
    private const int IconSmall = 0;
    private const int IconBig = 1;

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, IntPtr lParam);

    private readonly MainViewModel _vm;
    private readonly TrayManager _tray;
    private readonly DispatcherTimer _liveSyncTimer;
    private Icon? _windowBigIcon;
    private Icon? _windowSmallIcon;
    private bool _allowRealExit;

    public MainWindow(bool dryRun)
    {
        InitializeComponent();

        _vm = new MainViewModel(dryRun);
        DataContext = _vm;

        _tray = new TrayManager();
        _tray.OpenRequested += () => Dispatcher.Invoke(RestoreFromTray);
        _tray.RestoreRequested += () => Dispatcher.Invoke(async () =>
        {
            RestoreFromTray();
            if (_vm.IsActive && !_vm.IsBusy)
            {
                await _vm.ToggleGameModeAsync();
            }
        });
        _tray.ExitRequested += () => Dispatcher.Invoke(async () => await HandleExitRequestedAsync());

        _vm.ActiveStateChanged += isActive => _tray.SetActiveState(isActive);

        // Fast 500ms live adaptive sync ONLY while window is visible (stopped completely in tray -> 0% CPU while gaming).
        _liveSyncTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _liveSyncTimer.Tick += async (_, _) =>
        {
            if (IsVisible && WindowState != WindowState.Minimized)
            {
                await _vm.SyncHealthAndAppsAsync();
            }
        };

        SourceInitialized += (_, _) => ApplyWindowTaskbarIcon();

        Loaded += async (_, _) =>
        {
            await _vm.InitializeAsync();
            _liveSyncTimer.Start();
        };
    }

    private void ApplyWindowTaskbarIcon()
    {
        try
        {
            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;

            var res = System.Windows.Application.GetResourceStream(new Uri("pack://application:,,,/Assets/app.ico"));
            if (res?.Stream is null) return;

            using var stream = res.Stream;
            _windowBigIcon = new Icon(stream, 48, 48);
            stream.Position = 0;
            _windowSmallIcon = new Icon(stream, 16, 16);

            SendMessage(hwnd, WmSetIcon, IconBig, _windowBigIcon.Handle);
            SendMessage(hwnd, WmSetIcon, IconSmall, _windowSmallIcon.Handle);
        }
        catch
        {
            // Fallback to XAML Icon attribute.
        }
    }

    private void OnTitleBarMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left && e.ButtonState == MouseButtonState.Pressed)
        {
            if (e.ClickCount == 2)
            {
                OnMaximizeRestoreClick(sender, e);
            }
            else
            {
                DragMove();
            }
        }
    }

    private void OnMaximizeRestoreClick(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
    }

    private void OnTitleCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private async void OnMasterToggleClick(object sender, RoutedEventArgs e)
    {
        await _vm.ToggleGameModeAsync();
    }

    private async void OnPurgeRamClick(object sender, RoutedEventArgs e)
    {
        await _vm.RePurgeRamNowAsync();
    }

    private async void OnCloseAppNowClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: RunningAppItemViewModel item })
        {
            await _vm.CloseAppNowAsync(item);
        }
    }

    private void OnToggleProtectAppClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: RunningAppItemViewModel item })
        {
            _vm.ToggleProtectApp(item);
        }
    }

    private async void OnManageWhitelistClick(object sender, RoutedEventArgs e)
    {
        var dialog = new WhitelistDialog(_vm.Config) { Owner = this };
        if (dialog.ShowDialog() == true && dialog.UpdatedConfig is not null)
        {
            await _vm.ApplyUpdatedConfigAsync(dialog.UpdatedConfig);
        }
    }

    private void OnToggleLogClick(object sender, RoutedEventArgs e)
    {
        _vm.ShowLogs = !_vm.ShowLogs;
    }

    private void OnMinimizeToTrayClick(object sender, RoutedEventArgs e)
    {
        HideToTray(showBalloon: true);
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowRealExit && _vm.IsActive)
        {
            e.Cancel = true;
            HideToTray(showBalloon: true);
            return;
        }

        _liveSyncTimer.Stop();
        _tray.Dispose();
        _windowBigIcon?.Dispose();
        _windowSmallIcon?.Dispose();
        base.OnClosing(e);
        System.Windows.Application.Current.Shutdown(0);
    }

    private void HideToTray(bool showBalloon)
    {
        _liveSyncTimer.Stop();
        Hide();

        // Trim resident RAM while minimized so overhead while gaming stays ~10-15 MB and 0% CPU.
        MemoryPurgeNative.TrimCurrentProcessWorkingSet();

        if (showBalloon)
        {
            _tray.ShowBalloon(
                "GameBoost in System Tray",
                _vm.IsActive
                    ? "Game Mode is ACTIVE (0% CPU). Right-click the tray icon to turn OFF & restore when done."
                    : "GameBoost minimized to system tray.");
        }
    }

    private async void RestoreFromTray()
    {
        Show();
        WindowState = WindowState.Normal;
        Activate();
        await _vm.SyncHealthAndAppsAsync();
        _liveSyncTimer.Start();
    }

    private async Task HandleExitRequestedAsync()
    {
        if (_vm.IsActive)
        {
            RestoreFromTray();
            var choice = System.Windows.MessageBox.Show(
                "Game Mode is still ACTIVE. Turn it OFF and restore your PC before exiting?",
                "GameBoost — Active Session",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.Cancel) return;

            if (choice == MessageBoxResult.Yes)
            {
                await _vm.ToggleGameModeAsync();
            }
        }

        _allowRealExit = true;
        Close();
    }
}
